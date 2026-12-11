using System.Security.Cryptography; // PBKDF2 for the ticket check codes
using System.Text; // Encoding.UTF8 for the CSV file
using TrainReservation.Client.Models; // data models
using TrainReservation.Client.Services; // the services
using TrainReservation.Client.UI; // colors and theme

namespace TrainReservation.Client.Pages; // namespace for the pages

public partial class ReportsPage : UserControl // reports page
{
    private record Report( // shape of the report result
        int Tickets, decimal Revenue, double AvgOccupancy, // number of tickets, revenue, average occupancy
        List<(string, double)> ByRoute, List<(string, double)> ByClass, // by route, by class
        List<(string, double)> ByDay, List<(string, double)> ByTrain); // by day, by train

    public ReportsPage() // create the page
    {
        InitializeComponent(); // build the controls
        dtpFrom.Value = DateTime.Today.AddDays(-14); // start date: two weeks ago
        dtpTo.Value = DateTime.Today.AddDays(6); // end date: 6 days from now
    }

    private void ReportsPage_Load(object sender, EventArgs e) => btnRefresh_Click(sender, e); // build the report as soon as the page opens

    // async: the report is built on a worker thread so the window stays responsive
    private async void btnRefresh_Click(object sender, EventArgs e) // when the refresh button is clicked
    {
        DateTime from = dtpFrom.Value.Date, to = dtpTo.Value.Date.AddDays(1); // the period (the end includes the whole day)
        if (from >= to) { Theme.Warn("'From' must be before 'To'."); return; } // the start must be before the end

        btnRefresh.Enabled = false; // disable the button until it finishes
        btnExport.Enabled = false; // the export shares the progress bar, so not at the same time
        progress.Style = ProgressBarStyle.Marquee; // no percentage here: just show that it is working
        progress.Visible = true; // show the loading bar
        lblStatus.Text = "Building report..."; // "building the report"
        try // try
        {
            var r = await Task.Run(() => Build(from, to)); // build the report in the background and wait for the result
            if (IsDisposed) return; // user navigated away while it was running
            lblSummary.Text = $"Tickets sold: {r.Tickets:N0}      Revenue: {r.Revenue:N2} EGP      Average occupancy: {r.AvgOccupancy:P0}"; // the summary
            chartRevenue.SetData(r.ByRoute); // chart: revenue by route
            chartClass.SetData(r.ByClass); // chart: tickets by class
            chartDaily.SetData(r.ByDay); // chart: tickets by day
            chartOccupancy.SetData(r.ByTrain); // chart: occupancy by train
            lblStatus.Text = $"Updated {DateTime.Now:HH:mm:ss}"; // last update time
        }
        catch (Exception ex) // if an error happens
        {
            if (!IsDisposed) lblStatus.Text = "Failed: " + ex.Message; // write the error
        }
        finally // in all cases
        {
            if (!IsDisposed) // if the page is still open
            {
                btnRefresh.Enabled = true; // enable the button again
                btnExport.Enabled = true; // and the export button
                progress.Visible = false; // hide the loading bar
            }
        }
    }

    // ---------- Passenger manifest export: background work with progress, cancel and a lock ----------

    private CancellationTokenSource exportCts; // set while an export is running; Cancel() asks it to stop

    private async void btnExport_Click(object sender, EventArgs e) // async event handler: the UI thread is free while it runs
    {
        if (exportCts != null) { Theme.Warn("An export is already running."); return; } // only one at a time
        DateTime from = dtpFrom.Value.Date, to = dtpTo.Value.Date.AddDays(1); // the period (the end includes the whole day)
        if (from >= to) { Theme.Warn("'From' must be before 'To'."); return; } // the start must be before the end

        using var dlg = new SaveFileDialog { Filter = "CSV file (*.csv)|*.csv", FileName = $"manifest_{from:yyyy-MM-dd}_{to.AddDays(-1):yyyy-MM-dd}.csv" }; // ask where to save
        if (dlg.ShowDialog(this) != DialogResult.OK) return; // the user closed the dialog
        string path = dlg.FileName; // the chosen file

        // copy the tickets here on the UI thread: the other pages only change the lists on this thread, so the copy is consistent
        var tickets = SampleData.Tickets.Where(t => t.Trip.Departure >= from && t.Trip.Departure < to)
                                        .OrderBy(t => t.Trip.Departure).ThenBy(t => t.Coach).ThenBy(t => t.Seat).ToList(); // in boarding order
        if (tickets.Count == 0) { Theme.Warn("No tickets in this period."); return; } // nothing to export

        exportCts = new CancellationTokenSource(); // a new token for this run
        SetExporting(true); // lock the buttons, show the progress bar
        lblStatus.Text = $"Processing {tickets.Count:N0} tickets..."; // status: processing
        // Progress<T> remembers the UI thread, so its callback runs there even when Report() is called from a worker
        var reporter = new Progress<int>(percent =>
        {
            if (IsDisposed) return; // the page was closed meanwhile
            progress.Value = percent; // move the bar
            lblStatus.Text = $"In progress... {percent}%"; // and show the number
        });
        try // try the export
        {
            var revenue = await Task.Run(() => ExportAsync(path, tickets, reporter, exportCts.Token)); // all the work happens off the UI thread
            lblStatus.Text = $"Completed: {tickets.Count:N0} tickets, {revenue:N2} EGP → {Path.GetFileName(path)}"; // status: completed
            Theme.Info("Manifest exported."); // small success note
        }
        catch (OperationCanceledException) // the user pressed Cancel (or left the page)
        {
            TryDelete(path); // never leave a half-written manifest behind
            if (!IsDisposed) lblStatus.Text = "Cancelled. No file was saved."; // status: cancelled
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) // disk full, file open in Excel, no permission...
        {
            TryDelete(path); // remove the broken file
            if (!IsDisposed) { lblStatus.Text = "Failed: " + ex.Message; Theme.Warn("The export failed:\n" + ex.Message); } // status: failed
        }
        finally // completed, cancelled or failed: always restore the page
        {
            exportCts.Dispose(); // free the token source
            exportCts = null; // no export running now
            if (!IsDisposed) SetExporting(false); // unlock the buttons so it can be started again
        }
    }

    private void btnCancel_Click(object sender, EventArgs e) // when the cancel button is clicked
    {
        exportCts?.Cancel(); // ask the workers to stop; they check the token between tickets
        lblStatus.Text = "Cancelling..."; // feedback until they actually stop
        btnCancel.Enabled = false; // one click is enough
    }

    protected override void OnHandleDestroyed(EventArgs e) // the page is closing (navigating away or logging out)
    {
        exportCts?.Cancel(); // stop a running export instead of leaving it working in the background
        base.OnHandleDestroyed(e); // normal cleanup
    }

    private void SetExporting(bool running) // switch the buttons between "running" and "ready"
    {
        btnExport.Enabled = btnRefresh.Enabled = dtpFrom.Enabled = dtpTo.Enabled = !running; // nothing to change while it runs
        btnCancel.Enabled = running; // cancel only while running
        progress.Style = ProgressBarStyle.Continuous; // a real percentage bar
        progress.Value = 0; // start empty
        progress.Visible = running; // show it only while running
    }

    /// <summary>Runs on worker threads. Builds one CSV line per ticket on several tasks at once, then writes the file.
    /// Returns the total revenue of the exported tickets.</summary>
    private static async Task<decimal> ExportAsync(string path, List<Ticket> tickets, IProgress<int> progress, CancellationToken token)
    {
        var lines = new string[tickets.Count]; // one slot per ticket: each worker only writes its own slots, so no lock is needed here
        var revenueByClass = new Dictionary<SeatClass, decimal>(); // SHARED by all workers → protected by the lock below
        object sync = new(); // the lock object for the shared counter and totals
        int done = 0, lastPercent = -1; // SHARED: how many tickets are finished, and the last percent reported

        int workers = Math.Clamp(Environment.ProcessorCount, 1, 4); // up to 4 tasks in parallel
        var tasks = Enumerable.Range(0, workers).Select(w => Task.Run(() => // start one task per worker
        {
            for (int i = w; i < tickets.Count; i += workers) // worker w takes tickets w, w+workers, w+2*workers...
            {
                token.ThrowIfCancellationRequested(); // cooperative cancellation: stop here if Cancel was pressed
                var t = tickets[i]; // the ticket
                lines[i] = string.Join(",", t.Code, Csv(t.Passenger.FullName), t.Trip.Train.Number, Csv(t.From.Station.Name), Csv(t.To.Station.Name),
                    t.Departs.ToString("yyyy-MM-dd HH:mm"), t.Class, t.Coach, t.Seat, t.Price.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    CheckCode(t)); // the CSV line (CheckCode is the slow part)

                int percent = -1; // -1 = nothing new to report
                lock (sync) // critical section: without it two workers could both read done=5 and both write 6
                {
                    done++; // one more ticket finished
                    revenueByClass[t.Class] = revenueByClass.GetValueOrDefault(t.Class) + t.Price; // add to the class total
                    int p = done * 90 / tickets.Count; // building the lines is 90% of the job
                    if (p != lastPercent) { lastPercent = p; percent = p; } // report each percent only once
                }
                if (percent >= 0) progress.Report(percent); // outside the lock: never call out while holding a lock
            }
        }, token)).ToArray(); // start them all now
        await Task.WhenAll(tasks); // wait for all workers (throws OperationCanceledException if cancelled)

        // the file is written with asynchronous I/O
        await using (var writer = new StreamWriter(path, false, Encoding.UTF8)) // UTF-8 so Excel shows Arabic names correctly
        {
            await writer.WriteLineAsync("Ticket,Passenger,Train,From,To,Departs,Class,Coach,Seat,Price,CheckCode"); // header row
            for (int i = 0; i < lines.Length; i++) // every ticket line
            {
                token.ThrowIfCancellationRequested(); // the user can still cancel while writing
                await writer.WriteLineAsync(lines[i]); // write one line
                if (i % 500 == 0) progress.Report(90 + i * 10 / lines.Length); // the last 10%
            }
            await writer.WriteLineAsync(); // empty line before the totals
            foreach (var (cls, sum) in revenueByClass.OrderBy(x => x.Key)) // totals per class, from the shared dictionary
                await writer.WriteLineAsync($"Total {cls},,,,,,,,,{sum.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }
        progress.Report(100); // finished
        return revenueByClass.Values.Sum(); // total revenue
    }

    static string Csv(string s) => s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; // quote a CSV field when needed

    /// <summary>8-character code printed on the manifest so the conductor can check a ticket was not altered.
    /// PBKDF2 makes it deliberately slow to compute, which is the CPU-heavy part of the export.</summary>
    // shortcut: fixed salt, so the code proves "not edited by hand" only; use a secret key per station if real anti-forgery is needed
    static string CheckCode(Ticket t)
    {
        string data = $"{t.Code}|{t.Trip.Id}|{t.Class}|{t.Coach}|{t.Seat}|{t.From.Station.Code}|{t.To.Station.Code}|{t.Price}"; // the fields that must not change
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(data, Encoding.UTF8.GetBytes("TR-manifest"), 20_000, HashAlgorithmName.SHA256, 4); // 20,000 rounds ≈ 4 s for 4,600 tickets on 4 workers; 4 bytes = 8 hex characters
        return Convert.ToHexString(hash); // as hex text
    }

    static void TryDelete(string path) // delete a file, if possible
    {
        try { File.Delete(path); } // delete it
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { System.Diagnostics.Debug.WriteLine("Could not delete " + path + ": " + ex.Message); } // locked: leave it, the status already says it failed
    }

    private static Report Build(DateTime from, DateTime to) // calculate the report
    {
        // snapshot the lists so the UI thread can keep adding while we read
        var trips = SampleData.Trips.Where(t => t.Departure >= from && t.Departure < to).ToList(); // the trips in the period
        var tickets = SampleData.Tickets.ToList().Where(t => trips.Contains(t.Trip)).ToList(); // the tickets of these trips

        // occupancy of a trip = seat-km sold / seat-km available
        double Occupancy(Models.Trip trip) // calculate the occupancy of one trip
        {
            double available = trip.Train.Capacity * (double)trip.Stops[^1].KmFromOrigin; // available = capacity × trip length
            double sold = tickets.Where(k => k.Trip == trip).Sum(k => (double)(k.To.KmFromOrigin - k.From.KmFromOrigin)); // sold = sum of ticket distances
            return available == 0 ? 0 : sold / available; // the percent
        }
        var occ = trips.Select(t => (Trip: t, Occ: Occupancy(t))).ToList(); // occupancy of each trip

        return new Report( // return the report
            tickets.Count, // number of tickets
            tickets.Sum(t => t.Price), // total revenue
            occ.Count == 0 ? 0 : occ.Average(o => o.Occ), // average occupancy
            tickets.GroupBy(t => t.Trip.Route).Select(g => (g.Key, (double)g.Sum(t => t.Price))).OrderByDescending(x => x.Item2).ToList(), // revenue per route, from biggest to smallest
            tickets.GroupBy(t => t.Class).Select(g => (g.Key.ToString(), (double)g.Count())).ToList(), // number of tickets per class
            tickets.GroupBy(t => t.Trip.Departure.Date).OrderBy(g => g.Key).TakeLast(7) // tickets per day (last 7 days)
                   .Select(g => (g.Key.ToString("ddd dd/MM"), (double)g.Count())).ToList(), // day name and count
            occ.GroupBy(o => o.Trip.Train.ToString()).Select(g => (g.Key, Math.Round(g.Average(o => o.Occ) * 100))).ToList()); // average occupancy of each train in percent
    }
}
