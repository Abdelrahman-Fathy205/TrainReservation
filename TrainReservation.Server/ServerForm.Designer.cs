namespace TrainReservation.Server;

partial class ServerForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        pnlTop = new Panel();
        lblStatus = new Label();
        btnStop = new Button();
        btnStart = new Button();
        txtPort = new TextBox();
        lblPort = new Label();
        lblTitle = new Label();
        pnlClients = new Panel();
        lstClients = new ListBox();
        lblClients = new Label();
        pnlLog = new Panel();
        lstLog = new ListBox();
        lblLog = new Label();
        pnlBottom = new Panel();
        btnReply = new Button();
        btnBroadcast = new Button();
        txtMessage = new TextBox();
        pnlTop.SuspendLayout();
        pnlClients.SuspendLayout();
        pnlLog.SuspendLayout();
        pnlBottom.SuspendLayout();
        SuspendLayout();
        //
        // pnlTop
        //
        pnlTop.BackColor = Color.FromArgb(23, 37, 84);
        pnlTop.Controls.Add(lblStatus);
        pnlTop.Controls.Add(btnStop);
        pnlTop.Controls.Add(btnStart);
        pnlTop.Controls.Add(txtPort);
        pnlTop.Controls.Add(lblPort);
        pnlTop.Controls.Add(lblTitle);
        pnlTop.Dock = DockStyle.Top;
        pnlTop.Name = "pnlTop";
        pnlTop.Size = new Size(1000, 64);
        pnlTop.TabIndex = 0;
        //
        // lblTitle
        //
        lblTitle.AutoSize = true;
        lblTitle.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(16, 16);
        lblTitle.Name = "lblTitle";
        lblTitle.Text = "Station Live Desk";
        //
        // lblPort
        //
        lblPort.AutoSize = true;
        lblPort.ForeColor = Color.White;
        lblPort.Location = new Point(240, 21);
        lblPort.Name = "lblPort";
        lblPort.Text = "Port";
        //
        // txtPort
        //
        txtPort.Location = new Point(282, 17);
        txtPort.MaxLength = 5;
        txtPort.Name = "txtPort";
        txtPort.Size = new Size(70, 30);
        txtPort.TabIndex = 0;
        //
        // btnStart
        //
        btnStart.BackColor = Color.FromArgb(22, 163, 74);
        btnStart.FlatAppearance.BorderSize = 0;
        btnStart.FlatStyle = FlatStyle.Flat;
        btnStart.ForeColor = Color.White;
        btnStart.Location = new Point(366, 15);
        btnStart.Name = "btnStart";
        btnStart.Size = new Size(110, 34);
        btnStart.TabIndex = 1;
        btnStart.Text = "Start";
        btnStart.UseVisualStyleBackColor = false;
        btnStart.Click += btnStart_Click;
        //
        // btnStop
        //
        btnStop.BackColor = Color.FromArgb(220, 38, 38);
        btnStop.FlatAppearance.BorderSize = 0;
        btnStop.FlatStyle = FlatStyle.Flat;
        btnStop.ForeColor = Color.White;
        btnStop.Location = new Point(484, 15);
        btnStop.Name = "btnStop";
        btnStop.Size = new Size(110, 34);
        btnStop.TabIndex = 2;
        btnStop.Text = "Stop";
        btnStop.UseVisualStyleBackColor = false;
        btnStop.Click += btnStop_Click;
        //
        // lblStatus
        //
        lblStatus.AutoSize = true;
        lblStatus.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblStatus.Location = new Point(612, 21);
        lblStatus.Name = "lblStatus";
        lblStatus.Text = "Stopped";
        //
        // pnlClients
        //
        pnlClients.Controls.Add(lstClients);
        pnlClients.Controls.Add(lblClients);
        pnlClients.Dock = DockStyle.Left;
        pnlClients.Name = "pnlClients";
        pnlClients.Padding = new Padding(12, 8, 6, 8);
        pnlClients.Size = new Size(340, 520);
        pnlClients.TabIndex = 1;
        //
        // lblClients
        //
        lblClients.Dock = DockStyle.Top;
        lblClients.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblClients.Name = "lblClients";
        lblClients.Size = new Size(322, 28);
        lblClients.Text = "Connected clients: 0";
        //
        // lstClients
        //
        lstClients.Dock = DockStyle.Fill;
        lstClients.HorizontalScrollbar = true;
        lstClients.IntegralHeight = false;
        lstClients.Name = "lstClients";
        lstClients.TabIndex = 0;
        //
        // pnlLog
        //
        pnlLog.Controls.Add(lstLog);
        pnlLog.Controls.Add(lblLog);
        pnlLog.Dock = DockStyle.Fill;
        pnlLog.Name = "pnlLog";
        pnlLog.Padding = new Padding(6, 8, 12, 8);
        pnlLog.TabIndex = 2;
        //
        // lblLog
        //
        lblLog.Dock = DockStyle.Top;
        lblLog.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblLog.Name = "lblLog";
        lblLog.Size = new Size(642, 28);
        lblLog.Text = "Server log";
        //
        // lstLog
        //
        lstLog.Dock = DockStyle.Fill;
        lstLog.HorizontalScrollbar = true;
        lstLog.IntegralHeight = false;
        lstLog.Name = "lstLog";
        lstLog.TabIndex = 0;
        //
        // pnlBottom
        //
        pnlBottom.Controls.Add(btnReply);
        pnlBottom.Controls.Add(btnBroadcast);
        pnlBottom.Controls.Add(txtMessage);
        pnlBottom.Dock = DockStyle.Bottom;
        pnlBottom.Name = "pnlBottom";
        pnlBottom.Size = new Size(1000, 56);
        pnlBottom.TabIndex = 3;
        //
        // txtMessage
        //
        txtMessage.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        txtMessage.Location = new Point(12, 14);
        txtMessage.MaxLength = 500;
        txtMessage.Name = "txtMessage";
        txtMessage.PlaceholderText = "Announcement or reply, e.g. \"Train 905 to Alexandria is delayed 15 minutes, platform 4\"";
        txtMessage.Size = new Size(670, 30);
        txtMessage.TabIndex = 0;
        txtMessage.KeyDown += txtMessage_KeyDown;
        //
        // btnReply
        //
        btnReply.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        btnReply.Location = new Point(692, 12);
        btnReply.Name = "btnReply";
        btnReply.Size = new Size(160, 34);
        btnReply.TabIndex = 1;
        btnReply.Text = "Reply to selected";
        btnReply.UseVisualStyleBackColor = true;
        btnReply.Click += btnReply_Click;
        //
        // btnBroadcast
        //
        btnBroadcast.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        btnBroadcast.BackColor = Color.FromArgb(30, 58, 138);
        btnBroadcast.FlatAppearance.BorderSize = 0;
        btnBroadcast.FlatStyle = FlatStyle.Flat;
        btnBroadcast.ForeColor = Color.White;
        btnBroadcast.Location = new Point(860, 12);
        btnBroadcast.Name = "btnBroadcast";
        btnBroadcast.Size = new Size(128, 34);
        btnBroadcast.TabIndex = 2;
        btnBroadcast.Text = "Broadcast";
        btnBroadcast.UseVisualStyleBackColor = false;
        btnBroadcast.Click += btnBroadcast_Click;
        //
        // ServerForm
        //
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(243, 244, 246);
        ClientSize = new Size(1000, 640);
        Controls.Add(pnlLog);
        Controls.Add(pnlClients);
        Controls.Add(pnlBottom);
        Controls.Add(pnlTop);
        Font = new Font("Segoe UI", 10F);
        MinimumSize = new Size(900, 500);
        Name = "ServerForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Train Reservation - Station Live Desk Server";
        pnlTop.ResumeLayout(false);
        pnlTop.PerformLayout();
        pnlClients.ResumeLayout(false);
        pnlLog.ResumeLayout(false);
        pnlBottom.ResumeLayout(false);
        pnlBottom.PerformLayout();
        ResumeLayout(false);
    }

    private Panel pnlTop;
    private Label lblTitle;
    private Label lblPort;
    private TextBox txtPort;
    private Button btnStart;
    private Button btnStop;
    private Label lblStatus;
    private Panel pnlClients;
    private Label lblClients;
    private ListBox lstClients;
    private Panel pnlLog;
    private Label lblLog;
    private ListBox lstLog;
    private Panel pnlBottom;
    private TextBox txtMessage;
    private Button btnReply;
    private Button btnBroadcast;
}
