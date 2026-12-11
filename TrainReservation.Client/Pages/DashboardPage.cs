using TrainReservation.Client.Models; // data models
using TrainReservation.Client.Services; // the services
using TrainReservation.Client.UI; // colors and theme

namespace TrainReservation.Client.Pages; // namespace for the pages

public partial class DashboardPage : UserControl // dashboard page
{
    private Ticket nextTicket; // the passenger's next ticket
    private readonly CancellationTokenSource countdownCts = new(); // tells the countdown thread to stop

    public DashboardPage() // create the page
    {
        InitializeComponent(); // build the controls
        Theme.StyleGrid(dgv); // style the table
        var now = DateTime.Now; // the current time
        var user = SampleData.CurrentUser; // the current user

        if (user.Role == UserRole.Admin) // if admin
        {
            var upcoming = SampleData.Trips.Where(t => t.Departure >= now).OrderBy(t => t.Departure).ToList(); // upcoming trips sorted by time
            SetCard(lblTitle1, lblValue1, "Upcoming trips", upcoming.Count.ToString()); // card: number of upcoming trips
            SetCard(lblTitle2, lblValue2, "Tickets sold", SampleData.Tickets.Count.ToString("N0")); // card: number of tickets sold
            SetCard(lblTitle3, lblValue3, "Active trains", SampleData.Trains.Count.ToString()); // card: number of trains
            SetCard(lblTitle4, lblValue4, "Revenue (EGP)", SampleData.Tickets.Sum(t => t.Price).ToString("N0")); // card: revenue
            lblList.Text = "Upcoming departures"; // table title
            dgv.Tag = "No upcoming trips. Schedule one on the Trips page."; // message when the table is empty
            dgv.DataSource = upcoming.Take(15).Select(t => new // show the first 15 trips
            {
                Train = t.Train.ToString(), // the train
                t.Route, // the route
                Departs = t.Departure.ToString("ddd dd MMM  HH:mm"), // departure time
                Arrives = t.Arrival.ToString("HH:mm"), // arrival time
                Booked = SampleData.Tickets.Count(k => k.Trip == t), // number booked
                Capacity = t.Train.Capacity // capacity
            }).ToList(); // turn them into a list
        }
        else // if passenger
        {
            var mine = SampleData.Tickets.Where(t => t.Passenger == user).ToList(); // my tickets
            var next = mine.Where(t => t.Departs >= now).OrderBy(t => t.Departs).ToList(); // my upcoming tickets, sorted
            SetCard(lblTitle1, lblValue1, "My tickets", mine.Count.ToString()); // card: number of my tickets
            SetCard(lblTitle2, lblValue2, "Upcoming journeys", next.Count.ToString()); // card: upcoming trips
            SetCard(lblTitle3, lblValue3, "Total spent (EGP)", mine.Sum(t => t.Price).ToString("N0")); // card: total paid
            SetCard(lblTitle4, lblValue4, "Next departure", next.Count > 0 ? next[0].Departs.ToString("dd MMM HH:mm") : "—"); // card: next trip
            lblList.Text = "Your upcoming journeys"; // table title
            dgv.Tag = "No upcoming journeys. Open Book a Ticket to find a train."; // message when the table is empty
            if (next.Count > 0) // if there is an upcoming trip
            {
                nextTicket = next[0]; // the nearest ticket
                var wait = nextTicket.Departs - now; // time left
                string inText = wait.TotalHours >= 48 ? $"in {(int)wait.TotalDays} days" // if more than 2 days, show in days
                              : wait.TotalHours >= 1 ? $"in {(int)wait.TotalHours} h {wait.Minutes} min" // if more than an hour, show in hours
                              : $"in {Math.Max(1, wait.Minutes)} min"; // otherwise in minutes
                lblNextRoute.Text = $"{nextTicket.From.Station.Name}  →  {nextTicket.To.Station.Name}"; // from where to where
                lblNextDetail.Text = $"{nextTicket.Departs:ddd dd MMM, HH:mm}  ({inText})   ·   Train {nextTicket.Trip.Train.Number}   ·   " + // the time and the train
                                     $"{nextTicket.Class} class   ·   Coach {nextTicket.Coach}, seat {nextTicket.Seat}"; // class, coach and seat
                pnlNextHost.Visible = true; // show the next trip card
            }
            dgv.DataSource = next.Select(t => new // show the upcoming tickets in the table
            {
                Ticket = t.Code, // ticket code
                Train = t.Trip.Train.ToString(), // the train
                From = t.From.Station.Name, // from
                To = t.To.Station.Name, // to
                Departs = t.Departs.ToString("ddd dd MMM  HH:mm"), // the time
                Seat = $"{t.Class} · Coach {t.Coach} · Seat {t.Seat}" // the seat
            }).ToList(); // turn them into a list
        }
    }

    protected override void OnLoad(EventArgs e) // the page is shown: its window handle exists now
    {
        base.OnLoad(e); // normal loading
        if (nextTicket == null) return; // admins and passengers without a trip have no countdown
        // a dedicated worker thread updates the "departs in" countdown every second
        var thread = new Thread(CountdownLoop) { IsBackground = true, Name = "Departure countdown" }; // background: never keeps the app alive on exit
        thread.Start(countdownCts.Token); // start it, passing the stop token
    }

    protected override void OnHandleDestroyed(EventArgs e) // the page is closing
    {
        countdownCts.Cancel(); // stop the countdown thread (not disposed: the thread may still be waiting on its WaitHandle)
        base.OnHandleDestroyed(e); // normal cleanup
    }

    private void CountdownLoop(object state) // runs on the worker thread, NOT the UI thread
    {
        var token = (CancellationToken)state; // the stop token
        while (!token.IsCancellationRequested) // until the page closes
        {
            var left = nextTicket.Departs - DateTime.Now; // time until departure
            string text = left > TimeSpan.Zero
                ? $"YOUR NEXT TRIP  ·  DEPARTS IN {(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}" // hh:mm:ss
                : "YOUR NEXT TRIP  ·  DEPARTING NOW"; // the time has come
            try { SetNextTitle(text); } // update the label safely
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException) { return; } // the page closed while we were updating: stop the thread
            token.WaitHandle.WaitOne(1000); // wait 1 s on this worker (never Thread.Sleep on the UI thread); wakes up at once on cancel
        }
    }

    private void SetNextTitle(string text) // thread-safe label update
    {
        if (InvokeRequired) { Invoke(() => SetNextTitle(text)); return; } // called from the worker: run this method again on the UI thread
        lblNextTitle.Text = text; // now on the UI thread: safe to touch the control
    }

    private void btnNextPrint_Click(object sender, EventArgs e) => TicketPrinter.Preview(nextTicket, this); // print the next ticket

    static void SetCard(Label title, Label value, string titleText, string valueText) // fill a card with a title and a value
    {
        title.Text = titleText; // the title
        value.Text = valueText; // the value
    }
}
