using System.Net.Sockets; // TcpClient, NetworkStream, SocketException
using TrainReservation.Shared; // Wire: message framing shared with the server

namespace TrainReservation.Client.Services; // namespace for the services

/// <summary>
/// TCP client for the Station Live Desk server (TrainReservation.Server).
/// Passengers and admins send requests to the station desk, receive replies, and get live announcements
/// (delays, platform changes) broadcast by the desk. Bookings are reported to the desk automatically while connected.
/// One connection for the whole app, so it stays open while the user moves between pages.
/// </summary>
public static class LiveDesk // the network client
{
    static readonly object stateLock = new(); // guards client/stream/cts: the UI thread and the receive loop both change them
    static TcpClient client; // the TCP connection (null when not connected)
    static NetworkStream stream; // the stream we read and write
    static CancellationTokenSource cts; // stops the receive loop
    static readonly SemaphoreSlim writeLock = new(1, 1); // one write at a time, so two sends never mix their bytes on the stream

    static readonly object historyLock = new(); // guards history: the receive loop adds from a worker thread, the page reads on the UI thread
    static readonly List<string> history = new(); // the conversation shown on the page

    /// <summary>Raised for every new history line. Raised on a worker thread: handlers must switch to the UI thread.</summary>
    public static event Action<string> LineAdded;
    /// <summary>Raised when the connection opens or closes (possibly on a worker thread).</summary>
    public static event Action StateChanged;

    public static string Endpoint { get; private set; } = ""; // "host:port" of the current server

    public static bool IsConnected { get { lock (stateLock) return client != null; } } // connected?

    public static string[] History { get { lock (historyLock) return history.ToArray(); } } // a copy, safe to use outside the lock

    public static void AddLine(string text) // add a line to the conversation
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {text}"; // with the time
        lock (historyLock) // critical section: the list is shared between threads
        {
            history.Add(line); // add it
            if (history.Count > 500) history.RemoveAt(0); // keep only the last 500 lines
        }
        LineAdded?.Invoke(line); // tell the page (outside the lock)
    }

    public static void ClearHistory() { lock (historyLock) history.Clear(); } // forget the conversation (on log out)

    public static async Task ConnectAsync(string host, int port, CancellationToken token) // open the connection
    {
        if (IsConnected) throw new InvalidOperationException("Already connected."); // the page checks this too
        var c = new TcpClient(); // a new TCP client
        try { await c.ConnectAsync(host, port, token); } // connect without blocking the UI thread
        catch { c.Dispose(); throw; } // free the socket, let the page show the error

        var loopCts = new CancellationTokenSource(); // token for the receive loop
        lock (stateLock) { client = c; stream = c.GetStream(); cts = loopCts; } // now we are connected
        Endpoint = $"{host}:{port}"; // remember where
        AddLine($"Connected to {Endpoint}"); // log it
        StateChanged?.Invoke(); // update the page

        _ = ReceiveLoopAsync(c.GetStream(), loopCts.Token); // keeps reading on its own until the connection ends
        try // introduce ourselves so the desk knows who we are
        {
            var u = SampleData.CurrentUser; // the logged-in user
            await SendAsync("HELLO", $"{u.FullName} ({u.Role})"); // first message
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) // the server dropped us at once
        {
            Disconnect("Connection lost: " + ex.Message); // clean up
            throw new IOException("The server closed the connection.", ex); // tell the page
        }
    }

    public static async Task SendAsync(string type, string text) // send one message to the server
    {
        NetworkStream s; CancellationToken token; // local copies, so a disconnect on another thread cannot change them under us
        lock (stateLock) { s = stream; token = cts?.Token ?? CancellationToken.None; } // read them together
        if (s == null) throw new InvalidOperationException("Not connected to the Live Desk."); // nothing to send to
        await writeLock.WaitAsync(token); // wait our turn: only one write on the stream at a time
        try { await Wire.WriteAsync(s, $"{type}|{text}", token); } // send the frame
        finally { writeLock.Release(); } // always let the next writer in
    }

    /// <summary>Best effort send for background notifications (for example a new booking). Never throws.</summary>
    public static async Task TryNotifyAsync(string type, string text)
    {
        if (!IsConnected) return; // not connected: nothing to do
        try { await SendAsync(type, text); } // send it
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException or OperationCanceledException) // the line dropped
        {
            AddLine("Could not notify the desk: " + ex.Message); // show it in the history instead of failing the booking
        }
    }

    /// <summary>Closes the connection. reason = the line to log, or null to log nothing.</summary>
    public static void Disconnect(string reason = "Disconnected.")
    {
        TcpClient c; CancellationTokenSource t; // what to close
        lock (stateLock) { c = client; t = cts; client = null; stream = null; cts = null; } // take them out first, so this runs only once
        if (c == null) return; // already closed (the button and the receive loop can both get here)
        t.Cancel(); // stop the receive loop
        c.Close(); // close the socket: the server sees us leave
        t.Dispose(); // free the token source
        if (reason != null) AddLine(reason); // log why
        StateChanged?.Invoke(); // update the page
    }

    // runs until the server closes the connection, the network fails, or we disconnect
    static async Task ReceiveLoopAsync(NetworkStream s, CancellationToken token)
    {
        string reason = "The server closed the connection."; // default reason
        try
        {
            while (true) // keep receiving: many messages over the same connection
            {
                string msg = await Wire.ReadAsync(s, token); // wait for the next message (no thread is blocked while waiting)
                if (msg == null) break; // the server closed the connection
                var (type, text) = Wire.Parse(msg); // split type and text
                AddLine(type switch // show it in a readable way
                {
                    "WELCOME" => "Desk: " + text, // greeting
                    "ACK" => "✓ " + text, // confirmation of our request
                    "REPLY" => "Desk → you: " + text, // personal answer from the agent
                    "BROADCAST" => "📢 Announcement: " + text, // sent to everyone
                    "BYE" => "Desk: " + text, // the server is shutting down
                    _ => msg // unknown: show as is
                });
            }
        }
        catch (OperationCanceledException) { reason = null; } // we disconnected on purpose: Disconnect already logged it
        catch (ObjectDisposedException) { reason = null; } // the socket was closed by Disconnect
        catch (IOException ex) { reason = "Connection lost: " + ex.Message; } // network failure or server crashed
        if (!token.IsCancellationRequested) Disconnect(reason); // only if nobody disconnected us already (never close a newer connection)
    }
}
