using System.Diagnostics; // Debug.WriteLine
using System.Net; // IPAddress, Dns, EndPoint
using System.Net.Sockets; // TcpListener, TcpClient, NetworkStream, SocketException
using TrainReservation.Shared; // Wire: message framing shared with the client

namespace TrainReservation.Server; // the server app

/// <summary>
/// Station Live Desk server. The Train Reservation client apps connect here over TCP. The desk agent sees every
/// connected passenger/admin, receives their requests and new bookings, replies to one client, or broadcasts an
/// announcement (delay, platform change) to all of them.
/// </summary>
public partial class ServerForm : Form // the server window
{
    sealed class Client // one connected client app
    {
        public int Id; // our number for it (#1, #2...)
        public TcpClient Tcp; // the connection
        public NetworkStream Stream; // its stream
        public EndPoint Address; // its IP address and port
        public volatile string Name = "(waiting for HELLO)"; // written by its task, read by the UI thread
        public readonly SemaphoreSlim WriteLock = new(1, 1); // a reply and a broadcast can hit the same client at once: one write at a time
        public override string ToString() => $"#{Id}  {Name}  [{Address}]"; // how it shows in the list
    }

    private TcpListener listener; // listens for new connections (null = server stopped)
    private CancellationTokenSource serverCts; // cancels the accept loop and every client loop
    private readonly object clientsLock = new(); // guards clients and nextId: every client task and the UI thread use them
    private readonly List<Client> clients = new(); // SHARED list of the active connections
    private int nextId; // SHARED counter for client numbers

    public ServerForm() // create the window
    {
        InitializeComponent(); // build the controls
        txtPort.Text = Wire.DefaultPort.ToString(); // default port
        UpdateUi(); // buttons for "stopped"
        Log("Ready. Press Start to listen for client apps."); // first log line
    }

    // ---------- start / stop ----------

    private async void btnStart_Click(object sender, EventArgs e) // when Start is clicked
    {
        if (listener != null) { Warn("The server is already running."); return; } // already running
        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535) // invalid port
        {
            Warn("The port must be a number from 1 to 65535."); txtPort.Focus(); return; // tell the user
        }

        var l = new TcpListener(IPAddress.Any, port); // listen on every network card (127.0.0.1 and the LAN address)
        try { l.Start(); } // start listening
        catch (SocketException ex) // most often: the port is already in use
        {
            Log($"Network error: could not start on port {port}: {ex.Message}"); // log it
            Warn($"Could not start the server on port {port}.\n{ex.Message}\n\nIs another program (or another server window) using this port?"); // tell the user
            return; // stay stopped
        }

        listener = l; // running now
        serverCts = new CancellationTokenSource(); // a new token for this run
        Log($"Server started. Listening on port {port}."); // log it
        Log("Clients on this PC connect to 127.0.0.1. Other PCs on the network use: " + string.Join(", ", LocalAddresses())); // which address to use
        UpdateUi(); // buttons for "running"
        await AcceptLoopAsync(l, serverCts.Token); // wait for clients without freezing the window
    }

    private async void btnStop_Click(object sender, EventArgs e) // when Stop is clicked
    {
        if (listener == null) { Warn("The server is not running."); return; } // nothing to stop
        btnStop.Enabled = false; // no double click
        await SendToAllAsync("BYE", "The station desk server is shutting down. Please reconnect later.", TimeSpan.FromSeconds(2)); // tell the clients first
        StopServer(); // then close everything
    }

    private void StopServer() // stop listening and close every connection
    {
        if (listener == null) return; // already stopped
        serverCts.Cancel(); // stops the accept loop and every client receive loop
        listener.Stop(); // stop listening on the port, it is free again
        Client[] all; // the clients to close
        lock (clientsLock) all = clients.ToArray(); // copy under the lock
        foreach (var c in all) c.Tcp.Close(); // close each connection: the client apps see the server leave
        serverCts.Dispose(); // free the token source
        listener = null; // stopped
        serverCts = null; // no token
        Log("Server stopped."); // log it
        UpdateUi(); // buttons for "stopped"
    }

    protected override void OnFormClosing(FormClosingEventArgs e) // the window is closing
    {
        StopServer(); // never leave the port or the connections open
        base.OnFormClosing(e); // normal closing
    }

    // ---------- networking ----------

    private async Task AcceptLoopAsync(TcpListener l, CancellationToken token) // accept clients until Stop
    {
        try
        {
            while (true) // keep accepting
            {
                TcpClient tcp = await l.AcceptTcpClientAsync(token); // wait for the next client (the UI stays responsive)
                var c = new Client { Tcp = tcp, Stream = tcp.GetStream(), Address = tcp.Client.RemoteEndPoint }; // wrap it
                lock (clientsLock) { c.Id = ++nextId; clients.Add(c); } // add it to the shared list safely
                Log($"Client #{c.Id} connected from {c.Address}."); // log it
                RefreshClients(); // show it in the list
                _ = Task.Run(() => HandleClientAsync(c, token)); // each client gets its own task: a slow client never blocks the others
            }
        }
        catch (OperationCanceledException) { Log("Stopped accepting new clients."); } // Stop was pressed
        catch (ObjectDisposedException) { Log("Stopped accepting new clients."); } // the listener was closed
        catch (SocketException ex) // the listener failed
        {
            Log("Network error while accepting clients: " + ex.Message); // log it
            if (!token.IsCancellationRequested) StopServer(); // and stop cleanly
        }
    }

    private async Task HandleClientAsync(Client c, CancellationToken token) // runs on a worker thread, one per client
    {
        string reason = "disconnected"; // why the connection ended
        try
        {
            await SendAsync(c, "WELCOME", $"Welcome to the Station Live Desk. You are client #{c.Id}.", token); // greet it
            while (true) // receive many messages over the same connection
            {
                string msg = await Wire.ReadAsync(c.Stream, token); // wait for the next message
                if (msg == null) break; // the client closed the connection
                var (type, text) = Wire.Parse(msg); // split it
                switch (type) // answer according to the type
                {
                    case "HELLO": // the client says who it is
                        c.Name = text.Length > 80 ? text[..80] : text; // keep a sane length
                        Log($"#{c.Id} is {c.Name}."); // log it
                        RefreshClients(); // show the name in the list
                        await SendAsync(c, "ACK", $"Hello {c.Name}, you are connected to the station desk.", token); // confirm
                        break;
                    case "REQ": // a question or request
                        Log($"Message received from #{c.Id} {c.Name}: {text}"); // log it
                        await SendAsync(c, "ACK", $"Request received: \"{(text.Length > 200 ? text[..200] + "..." : text)}\". An agent will answer shortly.", token); // confirmation (echo), kept short
                        break;
                    case "BOOKED": // the client booked a ticket
                        Log($"New booking from #{c.Id} {c.Name}: {text}"); // log it
                        await SendAsync(c, "ACK", $"The desk registered your booking {text.Split(' ')[0]}.", token); // confirm
                        break;
                    default: // something we do not know
                        Log($"Unknown message from #{c.Id}: {msg}"); // log it
                        await SendAsync(c, "ACK", "Unknown request type.", token); // tell the client
                        break;
                }
            }
        }
        catch (OperationCanceledException) { reason = "disconnected (server stopped)"; } // Stop was pressed
        catch (ObjectDisposedException) { reason = "disconnected (server stopped)"; } // the socket was closed by StopServer
        catch (IOException ex) { reason = "lost: " + ex.Message; } // the client crashed or the network dropped
        finally // always remove the client, whatever happened
        {
            lock (clientsLock) clients.Remove(c); // remove it from the shared list safely
            c.Tcp.Close(); // free the socket
            Log($"Client #{c.Id} ({c.Name}) {reason}."); // log it
            RefreshClients(); // update the list; the other clients are not affected
        }
    }

    private static async Task SendAsync(Client c, string type, string text, CancellationToken token) // send one message to one client
    {
        await c.WriteLock.WaitAsync(token); // wait our turn on this client's stream
        try { await Wire.WriteAsync(c.Stream, $"{type}|{text}", token); } // send the frame
        finally { c.WriteLock.Release(); } // let the next writer in
    }

    /// <summary>Sends to every connected client at the same time; returns how many received it.</summary>
    private async Task<int> SendToAllAsync(string type, string text, TimeSpan? timeout = null)
    {
        Client[] targets; // who to send to
        lock (clientsLock) targets = clients.ToArray(); // copy under the lock: we cannot await inside a lock
        if (targets.Length == 0) return 0; // nobody connected
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(serverCts.Token); // stops if the server stops
        if (timeout != null) cts.CancelAfter(timeout.Value); // and after the timeout, if given
        var results = await Task.WhenAll(targets.Select(async c => // send to all clients in parallel
        {
            try { await SendAsync(c, type, text, cts.Token); return 1; } // sent
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException) // this client is gone
            {
                Log($"Could not reach #{c.Id} ({c.Name}): {ex.Message}"); // log it; the others still get the message
                return 0; // not sent
            }
        }));
        return results.Sum(); // how many got it
    }

    // ---------- desk actions ----------

    private async void btnBroadcast_Click(object sender, EventArgs e) // when Broadcast is clicked
    {
        string text = txtMessage.Text.Trim(); // the announcement
        if (listener == null) { Warn("Start the server first."); return; } // not running
        if (text.Length == 0) { Warn("Type the announcement first."); txtMessage.Focus(); return; } // empty
        int sent = await SendToAllAsync("BROADCAST", text); // send to everyone
        if (sent == 0) { Warn("No clients are connected."); return; } // nobody got it
        Log($"Broadcast sent to {sent} client(s): {text}"); // log it
        txtMessage.Clear(); // ready for the next one
    }

    private async void btnReply_Click(object sender, EventArgs e) // when Reply to selected is clicked
    {
        string text = txtMessage.Text.Trim(); // the reply
        if (listener == null) { Warn("Start the server first."); return; } // not running
        if (lstClients.SelectedItem is not Client c) { Warn("Select a client in the list first."); return; } // nobody selected
        if (text.Length == 0) { Warn("Type the reply first."); txtMessage.Focus(); return; } // empty
        try
        {
            await SendAsync(c, "REPLY", text, serverCts.Token); // send to that client only
            Log($"Message sent to #{c.Id} ({c.Name}): {text}"); // log it
            txtMessage.Clear(); // ready for the next one
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException) // it left meanwhile
        {
            Log($"Could not reach #{c.Id} ({c.Name}): {ex.Message}"); // log it
            Warn("That client is no longer connected."); // tell the agent
        }
    }

    private void txtMessage_KeyDown(object sender, KeyEventArgs e) // Enter = broadcast
    {
        if (e.KeyCode != Keys.Enter) return; // only Enter
        e.SuppressKeyPress = true; // no beep
        btnBroadcast.PerformClick(); // broadcast
    }

    // ---------- thread-safe UI updates (called from client tasks on worker threads) ----------

    private void Log(string text) // add a line to the server log
    {
        if (IsDisposed) return; // the window is gone
        if (InvokeRequired) // we are on a worker thread
        {
            try { BeginInvoke(() => Log(text)); } // run this again on the UI thread (BeginInvoke: the worker does not wait)
            catch (InvalidOperationException ex) { Debug.WriteLine("Log after window closed: " + ex.Message); } // closing: nowhere to show it
            return; // done here
        }
        lstLog.Items.Add($"[{DateTime.Now:HH:mm:ss}] {text}"); // on the UI thread: safe to touch the control
        lstLog.TopIndex = lstLog.Items.Count - 1; // scroll to the newest line
    }

    private void RefreshClients() // redraw the connected-clients list from the shared list
    {
        if (IsDisposed) return; // the window is gone
        if (InvokeRequired) // we are on a worker thread
        {
            try { BeginInvoke(RefreshClients); } // run this again on the UI thread
            catch (InvalidOperationException ex) { Debug.WriteLine("Refresh after window closed: " + ex.Message); } // closing
            return; // done here
        }
        Client[] snapshot; // copy of the list
        lock (clientsLock) snapshot = clients.ToArray(); // read the shared list safely
        var selected = lstClients.SelectedItem as Client; // keep the selection
        lstClients.BeginUpdate(); // no flicker
        lstClients.Items.Clear(); // rebuild
        lstClients.Items.AddRange(snapshot); // the active connections
        if (selected != null && snapshot.Contains(selected)) lstClients.SelectedItem = selected; // restore the selection
        lstClients.EndUpdate(); // draw
        lblClients.Text = $"Connected clients: {snapshot.Length}"; // the count
        UpdateUi(); // the status line shows the count too
    }

    private void UpdateUi() // enable the controls that make sense now
    {
        bool running = listener != null; // running?
        btnStart.Enabled = txtPort.Enabled = !running; // the port can change only while stopped
        btnStop.Enabled = btnBroadcast.Enabled = btnReply.Enabled = running; // actions need a running server
        int count; // number of clients
        lock (clientsLock) count = clients.Count; // read safely
        lblStatus.Text = running ? $"●  Listening on port {txtPort.Text.Trim()}  ·  {count} client(s)" : "○  Stopped"; // the status
        lblStatus.ForeColor = running ? Color.FromArgb(22, 163, 74) : Color.FromArgb(107, 114, 128); // green when running
    }

    private static IEnumerable<string> LocalAddresses() // this PC's IPv4 addresses on the network
    {
        try
        {
            return Dns.GetHostAddresses(Dns.GetHostName()) // all addresses of this computer
                      .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) // IPv4, not 127.0.0.1
                      .Select(a => a.ToString()).DefaultIfEmpty("(no network)").ToList(); // as text
        }
        catch (SocketException ex) { return new[] { "(unknown: " + ex.Message + ")" }; } // DNS failed
    }

    private static void Warn(string text) => // warning message box
        MessageBox.Show(text, "Live Desk Server", MessageBoxButtons.OK, MessageBoxIcon.Warning); // with a warning icon
}
