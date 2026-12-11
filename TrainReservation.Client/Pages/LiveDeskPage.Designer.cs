namespace TrainReservation.Client.Pages;

partial class LiveDeskPage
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
        lblState = new Label();
        btnDisconnect = new Button();
        btnConnect = new Button();
        txtPort = new TextBox();
        lblPort = new Label();
        txtHost = new TextBox();
        lblHost = new Label();
        pnlBottom = new Panel();
        btnSend = new Button();
        txtMessage = new TextBox();
        lstMessages = new ListBox();
        pnlTop.SuspendLayout();
        pnlBottom.SuspendLayout();
        SuspendLayout();
        //
        // pnlTop
        //
        pnlTop.Controls.Add(lblState);
        pnlTop.Controls.Add(btnDisconnect);
        pnlTop.Controls.Add(btnConnect);
        pnlTop.Controls.Add(txtPort);
        pnlTop.Controls.Add(lblPort);
        pnlTop.Controls.Add(txtHost);
        pnlTop.Controls.Add(lblHost);
        pnlTop.Dock = DockStyle.Top;
        pnlTop.Name = "pnlTop";
        pnlTop.Size = new Size(1000, 56);
        pnlTop.TabIndex = 0;
        //
        // lblHost
        //
        lblHost.AutoSize = true;
        lblHost.Location = new Point(0, 12);
        lblHost.Name = "lblHost";
        lblHost.Text = "Server";
        //
        // txtHost
        //
        txtHost.Location = new Point(60, 8);
        txtHost.MaxLength = 255;
        txtHost.Name = "txtHost";
        txtHost.Size = new Size(160, 30);
        txtHost.TabIndex = 0;
        txtHost.Text = "127.0.0.1";
        //
        // lblPort
        //
        lblPort.AutoSize = true;
        lblPort.Location = new Point(234, 12);
        lblPort.Name = "lblPort";
        lblPort.Text = "Port";
        //
        // txtPort
        //
        txtPort.Location = new Point(276, 8);
        txtPort.MaxLength = 5;
        txtPort.Name = "txtPort";
        txtPort.Size = new Size(70, 30);
        txtPort.TabIndex = 1;
        //
        // btnConnect
        //
        btnConnect.BackColor = Color.FromArgb(30, 58, 138);
        btnConnect.FlatAppearance.BorderSize = 0;
        btnConnect.FlatStyle = FlatStyle.Flat;
        btnConnect.ForeColor = Color.White;
        btnConnect.Location = new Point(362, 6);
        btnConnect.Name = "btnConnect";
        btnConnect.Size = new Size(110, 34);
        btnConnect.TabIndex = 2;
        btnConnect.Text = "Connect";
        btnConnect.UseVisualStyleBackColor = false;
        btnConnect.Click += btnConnect_Click;
        //
        // btnDisconnect
        //
        btnDisconnect.Location = new Point(480, 6);
        btnDisconnect.Name = "btnDisconnect";
        btnDisconnect.Size = new Size(110, 34);
        btnDisconnect.TabIndex = 3;
        btnDisconnect.Text = "Disconnect";
        btnDisconnect.UseVisualStyleBackColor = true;
        btnDisconnect.Click += btnDisconnect_Click;
        //
        // lblState
        //
        lblState.AutoSize = true;
        lblState.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        lblState.ForeColor = Color.FromArgb(107, 114, 128);
        lblState.Location = new Point(606, 12);
        lblState.Name = "lblState";
        lblState.Text = "○  Not connected";
        //
        // pnlBottom
        //
        pnlBottom.Controls.Add(btnSend);
        pnlBottom.Controls.Add(txtMessage);
        pnlBottom.Dock = DockStyle.Bottom;
        pnlBottom.Name = "pnlBottom";
        pnlBottom.Size = new Size(1000, 56);
        pnlBottom.TabIndex = 2;
        //
        // txtMessage
        //
        txtMessage.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        txtMessage.Location = new Point(0, 16);
        txtMessage.MaxLength = 500;
        txtMessage.Name = "txtMessage";
        txtMessage.PlaceholderText = "Ask the station desk, e.g. \"Is train 905 on time?\" or \"Which platform for Alexandria?\"";
        txtMessage.Size = new Size(870, 30);
        txtMessage.TabIndex = 0;
        txtMessage.KeyDown += txtMessage_KeyDown;
        //
        // btnSend
        //
        btnSend.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        btnSend.BackColor = Color.FromArgb(22, 163, 74);
        btnSend.FlatAppearance.BorderSize = 0;
        btnSend.FlatStyle = FlatStyle.Flat;
        btnSend.ForeColor = Color.White;
        btnSend.Location = new Point(880, 14);
        btnSend.Name = "btnSend";
        btnSend.Size = new Size(120, 34);
        btnSend.TabIndex = 1;
        btnSend.Text = "Send";
        btnSend.UseVisualStyleBackColor = false;
        btnSend.Click += btnSend_Click;
        //
        // lstMessages
        //
        lstMessages.BackColor = Color.White;
        lstMessages.BorderStyle = BorderStyle.FixedSingle;
        lstMessages.Dock = DockStyle.Fill;
        lstMessages.ForeColor = Color.FromArgb(17, 24, 39);
        lstMessages.HorizontalScrollbar = true;
        lstMessages.IntegralHeight = false;
        lstMessages.ItemHeight = 23;
        lstMessages.Name = "lstMessages";
        lstMessages.TabIndex = 1;
        //
        // LiveDeskPage
        //
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(243, 244, 246);
        Controls.Add(lstMessages);
        Controls.Add(pnlBottom);
        Controls.Add(pnlTop);
        Font = new Font("Segoe UI", 10F);
        Name = "LiveDeskPage";
        Size = new Size(1000, 640);
        pnlTop.ResumeLayout(false);
        pnlTop.PerformLayout();
        pnlBottom.ResumeLayout(false);
        pnlBottom.PerformLayout();
        ResumeLayout(false);
    }

    private Panel pnlTop;
    private Label lblHost;
    private TextBox txtHost;
    private Label lblPort;
    private TextBox txtPort;
    private Button btnConnect;
    private Button btnDisconnect;
    private Label lblState;
    private Panel pnlBottom;
    private TextBox txtMessage;
    private Button btnSend;
    private ListBox lstMessages;
}
