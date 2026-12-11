using System.Text.Json; // read appsettings.json
using Microsoft.Data.SqlClient; // ADO.NET provider for SQL Server
using TrainReservation.Client.Models; // the data models

namespace TrainReservation.Client.Services; // namespace for the services

/// <summary>
/// SQL Server storage with ADO.NET. At start-up the tables are loaded into the lists in <see cref="SampleData"/>
/// (the pages work on those lists); every add / update / delete is then written back right away with
/// parameterized SQL inside a transaction. Every database call is asynchronous (OpenAsync, ExecuteNonQueryAsync,
/// ExecuteReaderAsync...), so the window never freezes while SQL Server works. If SQL Server cannot be reached,
/// the app falls back to the JSON file.
/// </summary>
public static class Db // the database class
{
    /// <summary>True when the data came from SQL Server and changes are saved there.</summary>
    public static bool Online { get; private set; } // false = JSON fallback mode

    static string connStr; // the connection string from appsettings.json

    /// <summary>Connects, creates the database and tables if needed, then loads the data.
    /// An empty database is filled from the saved JSON file, or with demo data. Returns false (after a warning) when SQL Server is unavailable.</summary>
    public static async Task<bool> TryInitAsync()
    {
        try
        {
            connStr = ReadConnectionString(); // where the database is
            await CreateDatabaseAsync(); // CREATE DATABASE if it does not exist
            await using var cn = await OpenAsync(); // open a connection to it
            string schema = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql")); // the table script
            await ExecAsync(cn, null, schema); // create the tables if missing
            if ((int)await ScalarAsync(cn, "SELECT COUNT(*) FROM Users") == 0) await FillEmptyDatabaseAsync(cn); // first run: copy the data in
            else await LoadAsync(cn); // later runs: read the data
            Online = true; // changes go to the database from now on
            return true; // success
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException or IOException or JsonException) // no SQL Server, bad config, missing script...
        {
            SampleData.ClearAll(); // drop anything half-loaded before the fallback loads the JSON file
            MessageBox.Show("Could not open the SQL Server database, so the app uses the local data file instead.\n\n" + ex.Message, // tell the user
                "Database", MessageBoxButtons.OK, MessageBoxIcon.Warning); // as a warning
            return false; // the caller falls back to JSON
        }
    }

    static string ReadConnectionString() // read the connection string from appsettings.json next to the .exe
    {
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json"); // the settings file
        using var doc = JsonDocument.Parse(File.ReadAllText(path)); // parse it
        return doc.RootElement.GetProperty("ConnectionString").GetString() // the value
               ?? throw new InvalidOperationException("ConnectionString is empty in appsettings.json."); // must be there
    }

    static async Task CreateDatabaseAsync() // create the database itself (needs a connection to master)
    {
        var b = new SqlConnectionStringBuilder(connStr); // split the connection string
        string name = b.InitialCatalog; // the database name
        b.InitialCatalog = "master"; // connect to the server's master database instead
        await using var master = new SqlConnection(b.ConnectionString); // connection to master
        await master.OpenAsync(); // open it without blocking the UI thread
        // the name cannot be a parameter in CREATE DATABASE, so it is quoted safely with QUOTENAME
        await ExecAsync(master, null, "IF DB_ID(@name) IS NULL BEGIN DECLARE @sql NVARCHAR(300) = N'CREATE DATABASE ' + QUOTENAME(@name); EXEC(@sql); END", ("name", name));
    }

    static async Task FillEmptyDatabaseAsync(SqlConnection cn) // first run: copy the existing data (or demo data) into the empty tables
    {
        if (!DataStore.TryLoad()) SampleData.Seed(); // keep the user's saved data if there is a JSON file, otherwise demo data
        await using var tx = (SqlTransaction)await cn.BeginTransactionAsync(); // all or nothing: a failure never leaves half the data in the database
        try
        {
            foreach (var u in SampleData.Users) await SaveAsync(cn, tx, u); // users first (tickets point at them)
            foreach (var s in SampleData.Stations) await SaveAsync(cn, tx, s); // stations
            foreach (var t in SampleData.Trains) await SaveAsync(cn, tx, t); // trains
            foreach (var t in SampleData.Trips) await SaveAsync(cn, tx, t); // trips and their stops
            foreach (var t in SampleData.Tickets) await SaveAsync(cn, tx, t); // tickets last
            await tx.CommitAsync(); // keep it all
        }
        catch { await tx.RollbackAsync(); throw; } // undo everything, then report the error
    }

    static async Task LoadAsync(SqlConnection cn) // read every table into the lists
    {
        await ReadAsync(cn, "SELECT Id, Username, FullName, Email, Phone, PasswordHash, Role FROM Users", r => SampleData.Users.Add(new User
        {
            Id = r.GetInt32(0), Username = r.GetString(1), FullName = r.GetString(2), Email = r.GetString(3),
            Phone = r.GetString(4), PasswordHash = r.GetString(5), Role = (UserRole)r.GetInt32(6)
        }));
        await ReadAsync(cn, "SELECT Id, Code, Name, City FROM Stations", r => SampleData.Stations.Add(new Station
        {
            Id = r.GetInt32(0), Code = r.GetString(1), Name = r.GetString(2), City = r.GetString(3)
        }));
        await ReadAsync(cn, "SELECT Id, Number, Name, FirstCoaches, SecondCoaches, EconomyCoaches, SeatsPerCoach FROM Trains", r => SampleData.Trains.Add(new Train
        {
            Id = r.GetInt32(0), Number = r.GetString(1), Name = r.GetString(2), FirstCoaches = r.GetInt32(3),
            SecondCoaches = r.GetInt32(4), EconomyCoaches = r.GetInt32(5), SeatsPerCoach = r.GetInt32(6)
        }));
        var users = SampleData.Users.ToDictionary(u => u.Id); // lookups by id, to rebuild the links
        var stations = SampleData.Stations.ToDictionary(s => s.Id);
        var trains = SampleData.Trains.ToDictionary(t => t.Id);

        await ReadAsync(cn, "SELECT Id, TrainId, Departure FROM Trips ORDER BY Id", r => SampleData.Trips.Add(new Trip
        {
            Id = r.GetInt32(0), Train = trains[r.GetInt32(1)], Departure = r.GetDateTime(2)
        }));
        var trips = SampleData.Trips.ToDictionary(t => t.Id);
        await ReadAsync(cn, "SELECT TripId, StationId, Km, Minutes FROM TripStops ORDER BY TripId, Seq", r => trips[r.GetInt32(0)].Stops.Add(new TripStop
        {
            Station = stations[r.GetInt32(1)], KmFromOrigin = r.GetInt32(2), MinutesFromStart = r.GetInt32(3)
        }));
        await ReadAsync(cn, "SELECT Id, TripId, PassengerId, FromSeq, ToSeq, Class, Coach, Seat, Price, BookedAt FROM Tickets ORDER BY Id", r =>
        {
            var trip = trips[r.GetInt32(1)]; // the ticket's trip
            SampleData.Tickets.Add(new Ticket
            {
                Id = r.GetInt32(0), Trip = trip, Passenger = users[r.GetInt32(2)],
                From = trip.Stops[r.GetInt32(3)], To = trip.Stops[r.GetInt32(4)], Class = (SeatClass)r.GetInt32(5),
                Coach = r.GetInt32(6), Seat = r.GetInt32(7), Price = r.GetDecimal(8), BookedAt = r.GetDateTime(9)
            });
        });
    }

    // ---------- write API used by the pages: await it; false (after a warning) = the database refused the change ----------

    public static Task<bool> SaveAsync(User u) => RunAsync((cn, tx) => SaveAsync(cn, tx, u)); // insert or update a user
    public static Task<bool> SaveAsync(Station s) => RunAsync((cn, tx) => SaveAsync(cn, tx, s)); // insert or update a station
    public static Task<bool> SaveAsync(Train t) => RunAsync((cn, tx) => SaveAsync(cn, tx, t)); // insert or update a train
    public static Task<bool> SaveAsync(Trip t) => RunAsync((cn, tx) => SaveAsync(cn, tx, t)); // insert or update a trip and its stops

    /// <summary>Saves several tickets (one booking of several seats) in ONE transaction: all seats are booked or none.</summary>
    public static Task<bool> SaveBookingAsync(IEnumerable<Ticket> tickets) => RunAsync(async (cn, tx) => { foreach (var t in tickets) await SaveAsync(cn, tx, t); });

    /// <summary>Deletes one row by id. table is always a constant from our own code, never user input.</summary>
    public static Task<bool> DeleteAsync(string table, int id) => RunAsync((cn, tx) => ExecAsync(cn, tx, $"DELETE FROM {table} WHERE Id = @Id", ("Id", id)));

    /// <summary>Search the user's tickets in SQL Server: when = 0 all, 1 upcoming, 2 past; text matches the ticket code,
    /// a station or the train. Returns the matching ticket ids, or null in JSON mode / when the query fails.</summary>
    public static async Task<HashSet<int>> SearchTicketIdsAsync(int passengerId, int when, string text)
    {
        if (!Online) return null; // JSON mode: the page filters in memory
        const string sql = """
            SELECT k.Id
            FROM Tickets k
            JOIN Trips tr     ON tr.Id = k.TripId
            JOIN Trains tn    ON tn.Id = tr.TrainId
            JOIN TripStops fs ON fs.TripId = k.TripId AND fs.Seq = k.FromSeq
            JOIN TripStops ts ON ts.TripId = k.TripId AND ts.Seq = k.ToSeq
            JOIN Stations f   ON f.Id = fs.StationId
            JOIN Stations t   ON t.Id = ts.StationId
            WHERE k.PassengerId = @p
              AND (@when = 0
                   OR (@when = 1 AND DATEADD(MINUTE, fs.Minutes, tr.Departure) >= @now)
                   OR (@when = 2 AND DATEADD(MINUTE, fs.Minutes, tr.Departure) <  @now))
              AND (@q = N''
                   OR N'TK' + FORMAT(k.Id, 'D5') LIKE @like
                   OR f.Name LIKE @like OR t.Name LIKE @like
                   OR tn.Number + N' - ' + tn.Name LIKE @like)
            """;
        string like = "%" + text.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%"; // the typed text is matched literally
        try
        {
            await using var cn = await OpenAsync(); // pooled connection
            await using var cmd = new SqlCommand(sql, cn); // the query
            cmd.Parameters.AddWithValue("@p", passengerId); // every value is a parameter: no SQL injection
            cmd.Parameters.AddWithValue("@when", when);
            cmd.Parameters.AddWithValue("@now", DateTime.Now);
            cmd.Parameters.AddWithValue("@q", text);
            cmd.Parameters.AddWithValue("@like", like);
            var ids = new HashSet<int>(); // the result
            await using var r = await cmd.ExecuteReaderAsync(); // run it without blocking the UI
            while (await r.ReadAsync()) ids.Add(r.GetInt32(0)); // collect the ids
            return ids; // done
        }
        catch (SqlException ex) // the database went away
        {
            System.Diagnostics.Debug.WriteLine("Ticket search failed, filtering in memory: " + ex.Message); // the page still works, from memory
            return null; // fall back to filtering in memory
        }
    }

    static Task SaveAsync(SqlConnection cn, SqlTransaction tx, User u) => UpsertAsync(cn, tx, "Users", u.Id,
        ("Username", u.Username), ("FullName", u.FullName), ("Email", u.Email), ("Phone", u.Phone), ("PasswordHash", u.PasswordHash), ("Role", (int)u.Role));

    static Task SaveAsync(SqlConnection cn, SqlTransaction tx, Station s) => UpsertAsync(cn, tx, "Stations", s.Id,
        ("Code", s.Code), ("Name", s.Name), ("City", s.City));

    static Task SaveAsync(SqlConnection cn, SqlTransaction tx, Train t) => UpsertAsync(cn, tx, "Trains", t.Id,
        ("Number", t.Number), ("Name", t.Name), ("FirstCoaches", t.FirstCoaches), ("SecondCoaches", t.SecondCoaches),
        ("EconomyCoaches", t.EconomyCoaches), ("SeatsPerCoach", t.SeatsPerCoach));

    static async Task SaveAsync(SqlConnection cn, SqlTransaction tx, Trip t) // a trip is its row plus its stop rows
    {
        await UpsertAsync(cn, tx, "Trips", t.Id, ("TrainId", t.Train.Id), ("Departure", t.Departure)); // the trip row
        await ExecAsync(cn, tx, "DELETE FROM TripStops WHERE TripId = @Id", ("Id", t.Id)); // replace its stops
        for (int i = 0; i < t.Stops.Count; i++) // one row per stop, in order
            await ExecAsync(cn, tx, "INSERT INTO TripStops (TripId, Seq, StationId, Km, Minutes) VALUES (@T, @S, @St, @K, @M)",
                ("T", t.Id), ("S", i), ("St", t.Stops[i].Station.Id), ("K", t.Stops[i].KmFromOrigin), ("M", t.Stops[i].MinutesFromStart));
    }

    static Task SaveAsync(SqlConnection cn, SqlTransaction tx, Ticket t) => UpsertAsync(cn, tx, "Tickets", t.Id,
        ("TripId", t.Trip.Id), ("PassengerId", t.Passenger.Id), ("FromSeq", t.Trip.Stops.IndexOf(t.From)), ("ToSeq", t.Trip.Stops.IndexOf(t.To)),
        ("Class", (int)t.Class), ("Coach", t.Coach), ("Seat", t.Seat), ("Price", t.Price), ("BookedAt", t.BookedAt));

    // ---------- helpers ----------

    /// <summary>Runs one change in its own transaction. JSON mode: nothing to do (the file is saved on exit).</summary>
    static async Task<bool> RunAsync(Func<SqlConnection, SqlTransaction, Task> work)
    {
        if (!Online) return true; // JSON fallback mode
        try
        {
            await using var cn = await OpenAsync(); // a pooled connection
            await using var tx = (SqlTransaction)await cn.BeginTransactionAsync(); // start the transaction
            try
            {
                await work(cn, tx); // all the commands of this change
                await tx.CommitAsync(); // keep them
            }
            catch { await tx.RollbackAsync(); throw; } // undo every command of this change, then report
            return true; // saved
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException) // server down, constraint violated, connection lost...
        {
            MessageBox.Show("The change could not be saved to the database, so it was not applied.\n\n" + ex.Message, // tell the user
                "Database", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false; // the page must not change its list either
        }
    }

    static async Task<SqlConnection> OpenAsync() // open a connection to our database
    {
        var cn = new SqlConnection(connStr); // the connection
        await cn.OpenAsync(); // open it without blocking the calling thread
        return cn; // the caller disposes it
    }

    // UPDATE the row; if it did not exist, INSERT it. Column names are constants from this file, values are parameters.
    static Task UpsertAsync(SqlConnection cn, SqlTransaction tx, string table, int id, params (string Col, object Val)[] cols)
    {
        string set = string.Join(", ", cols.Select(c => $"{c.Col} = @{c.Col}")); // "Name = @Name, ..."
        string names = string.Join(", ", cols.Select(c => c.Col)); // "Name, ..."
        string values = string.Join(", ", cols.Select(c => "@" + c.Col)); // "@Name, ..."
        return ExecAsync(cn, tx, $"UPDATE {table} SET {set} WHERE Id = @Id; IF @@ROWCOUNT = 0 INSERT INTO {table} (Id, {names}) VALUES (@Id, {values})",
            cols.Append(("Id", id)).ToArray());
    }

    static async Task ExecAsync(SqlConnection cn, SqlTransaction tx, string sql, params (string Name, object Val)[] ps) // run a command with parameters
    {
        await using var cmd = new SqlCommand(sql, cn, tx); // the command, inside the transaction if there is one
        foreach (var (name, val) in ps) cmd.Parameters.AddWithValue("@" + name, val); // parameters: never string-concatenated values
        await cmd.ExecuteNonQueryAsync(); // run it
    }

    static async Task<object> ScalarAsync(SqlConnection cn, string sql) { await using var cmd = new SqlCommand(sql, cn); return await cmd.ExecuteScalarAsync(); } // one value

    static async Task ReadAsync(SqlConnection cn, string sql, Action<SqlDataReader> row) // run a query and handle each row
    {
        await using var cmd = new SqlCommand(sql, cn); // the query
        await using var r = await cmd.ExecuteReaderAsync(); // read the result
        while (await r.ReadAsync()) row(r); // one row at a time
    }
}
