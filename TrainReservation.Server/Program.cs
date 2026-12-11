namespace TrainReservation.Server; // the server app

static class Program // the server program starts here
{
    [STAThread] // needed by Windows Forms
    static void Main() // first code that runs
    {
        ApplicationConfiguration.Initialize(); // fonts and DPI settings
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); // show unexpected UI errors instead of crashing
        Application.ThreadException += (s, e) => // an unexpected error on the UI thread
            MessageBox.Show("Unexpected error:\n" + e.Exception.Message, "Live Desk Server", MessageBoxButtons.OK, MessageBoxIcon.Error); // show it
        Shared.Wire.SelfCheck(); // framing round trip (debug builds only)
        Application.Run(new ServerForm()); // open the server window
    }
}
