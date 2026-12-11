using System.Diagnostics; // Debug.WriteLine
using System.Net.Sockets; // SocketException
using TrainReservation.Client.Services; // LiveDesk (the TCP client)
using TrainReservation.Client.UI; // colors and messages
using TrainReservation.Shared; // Wire.DefaultPort

namespace TrainReservation.Client.Pages; // namespace for the pages

/// <summary>Live Desk page: connect to the station desk server, send requests, see replies and announcements.</summary>
public partial class LiveDeskPage : UserControl // the network client page
{
    private CancellationTokenSource connectCts; // set while connecting; Disconnect cancels it

    public LiveDeskPage() // create the page
    {
        InitializeComponent(); // build the controls
        txtPort.Text = Wire.DefaultPort.ToString(); // default port
    }

    protected override void OnLoad(EventArgs e) // the page is shown: its handle exists, so BeginInvoke works
    {
        base.OnLoad(e); // normal loading
        lstMessages.Items.AddRange(LiveDesk.History); // the conversation so far (the connection survives page changes)
        ScrollToEnd(); // show the newest line
        LiveDesk.LineAdded += OnLineAdded; // listen for new lines
        LiveDesk.StateChanged += OnStateChanged; // and for connect/disconnect
        UpdateUi(); // buttons for the current state
    }

    protected override void OnHandleDestroyed(EventArgs e) // the page is closing
    {
        LiveDesk.LineAdded -= OnLineAdded; // stop listening, the connection itself stays open
        LiveDesk.StateChanged -= OnStateChanged; // same
        connectCts?.Cancel(); // stop a connect that is still waiting
        base.OnHandleDestroyed(e); // normal cleanup
    }

    // the two handlers below are called on the receive loop's worker thread
    private void OnLineAdded(string line) => OnUi(() => { lstMessages.Items.Add(line); ScrollToEnd(); }); // add the line on the UI thread
    private void OnStateChanged() => OnUi(UpdateUi); // refresh the buttons on the UI thread

    private void OnUi(Action action) // run an action on the UI thread, whatever thread we are on
    {
        if (IsDisposed) return; // the page is gone
        if (!InvokeRequired) { action(); return; } // already on the UI thread
        try { BeginInvoke(action); } // queue it on the UI thread; never touch controls from a worker thread
        catch (InvalidOperationException ex) { Debug.WriteLine("Live Desk page closed before update: " + ex.Message); } // the page closed in between
    }

    private async void btnConnect_Click(object sender, EventArgs e) // when Connect is clicked
    {
        string host = txtHost.Text.Trim(); // the server address
        if (host.Length == 0) { Theme.Warn("Enter the server address, for example 127.0.0.1."); txtHost.Focus(); return; } // empty address
        if (!int.TryParse(txtPort.Text.Trim(), out int port) || port < 1 || port > 65535) // invalid port
        {
            Theme.Warn("The port must be a number from 1 to 65535."); txtPort.Focus(); return; // tell the user
        }
        if (LiveDesk.IsConnected || connectCts != null) { Theme.Warn("Already connected."); return; } // already connected

        connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(10)); // give up after 10 seconds
        LiveDesk.AddLine($"Connecting to {host}:{port}..."); // log it
        UpdateUi(); // show "connecting"
        try
        {
            await LiveDesk.ConnectAsync(host, port, connectCts.Token); // connect without freezing the window
        }
        catch (OperationCanceledException) // timeout or the user pressed Disconnect
        {
            LiveDesk.AddLine("Connection cancelled or timed out."); // log it
        }
        catch (SocketException ex) // server not running, wrong address, wrong port...
        {
            LiveDesk.AddLine("Connection failed: " + ex.Message); // log it
            if (!IsDisposed) Theme.Warn($"Could not connect to {host}:{port}.\n{ex.Message}\n\nIs the Live Desk server running?"); // and tell the user
        }
        catch (IOException ex) // the server dropped us right away
        {
            LiveDesk.AddLine("Connection failed: " + ex.Message); // log it
        }
        finally // always restore the page
        {
            connectCts.Dispose(); // free the token source
            connectCts = null; // not connecting anymore
            if (!IsDisposed) UpdateUi(); // buttons for the new state
        }
    }

    private void btnDisconnect_Click(object sender, EventArgs e) // when Disconnect is clicked
    {
        if (connectCts != null) { connectCts.Cancel(); return; } // still connecting: cancel it
        LiveDesk.Disconnect("You disconnected."); // close the connection
    }

    private async void btnSend_Click(object sender, EventArgs e) // when Send is clicked
    {
        string text = txtMessage.Text.Trim(); // the message
        if (text.Length == 0) { Theme.Warn("Type a message first."); txtMessage.Focus(); return; } // empty message
        if (!LiveDesk.IsConnected) { Theme.Warn("Connect to the Live Desk first."); return; } // no connection

        btnSend.Enabled = false; // no double send
        try
        {
            await LiveDesk.SendAsync("REQ", text); // send the request to the server
            LiveDesk.AddLine("You: " + text); // show it in the conversation
            txtMessage.Clear(); // ready for the next message
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException or OperationCanceledException) // the line dropped
        {
            LiveDesk.Disconnect("Send failed: " + ex.Message); // close and log it
        }
        finally
        {
            if (!IsDisposed) { UpdateUi(); txtMessage.Focus(); } // restore the page
        }
    }

    private void txtMessage_KeyDown(object sender, KeyEventArgs e) // Enter sends the message
    {
        if (e.KeyCode != Keys.Enter) return; // only Enter
        e.SuppressKeyPress = true; // no beep
        if (btnSend.Enabled) btnSend.PerformClick(); // send
    }

    private void UpdateUi() // enable the controls that make sense now
    {
        bool connected = LiveDesk.IsConnected, connecting = connectCts != null; // the current state
        txtHost.Enabled = txtPort.Enabled = btnConnect.Enabled = !connected && !connecting; // address only while disconnected
        btnDisconnect.Enabled = connected || connecting; // disconnect (or cancel connecting)
        btnDisconnect.Text = connecting ? "Cancel" : "Disconnect"; // the button cancels a pending connect
        txtMessage.Enabled = btnSend.Enabled = connected; // sending needs a connection
        lblState.Text = connected ? $"●  Connected to {LiveDesk.Endpoint}" : connecting ? "◌  Connecting..." : "○  Not connected"; // the status
        lblState.ForeColor = connected ? Theme.Success : Theme.Muted; // green when connected
    }

    private void ScrollToEnd() { if (lstMessages.Items.Count > 0) lstMessages.TopIndex = lstMessages.Items.Count - 1; } // show the newest line
}
