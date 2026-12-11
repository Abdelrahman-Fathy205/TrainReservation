# Train Reservation

A Windows Forms desktop app (GUI) for booking train tickets. Passengers search trips, pick seats from a seat map and print their tickets; admins manage stations, trains and trips and view reports.

The solution has two applications:

| Project | What it is |
|---|---|
| `TrainReservation.Client` | The reservation app (passengers and admins). Includes the **Live Desk** page, the TCP client. |
| `TrainReservation.Server` | The **Station Live Desk** server: a Windows Forms TCP server the client apps connect to. |

## Features

- **Login / Register** with two roles: Admin and Passenger
- **Dashboard** with summary numbers and, for passengers, a "your next trip" card with a print button
- **Dark mode**: the button at the bottom of the sidebar (or Ctrl+D); the choice is remembered
- **Keyboard**: Ctrl+1, Ctrl+2... switch pages; Enter searches or books; arrow keys pick a seat; on My Tickets, Enter prints and Delete cancels
- **Search Trips** between stations, with fares by seat class (First, Second, Economy)
- **Seat selection** on a visual seat map per coach
- **My Tickets**: view, print (or save as PDF via *Microsoft Print to PDF*) and cancel upcoming bookings
- **Admin pages**: Stations, Trains, Trips and Reports (a train can't be scheduled on two overlapping trips)
- **Passenger manifest export** (Reports page): CSV of all tickets in the period with a check code per ticket, built in the background with a progress bar and a Cancel button
- **Live Desk** (both roles): connect to the station desk server, send requests, get confirmations, personal replies and live announcements; new bookings are reported to the desk automatically

## Requirements

- Windows
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server LocalDB (installed with Visual Studio's *Data storage and processing* workload) or any SQL Server instance

## Build and run

Open `TrainReservation.slnx` in Visual Studio 2022 (17.13 or newer), then:

1. Right-click the solution → **Configure Startup Projects…** → **Multiple startup projects** → set both `TrainReservation.Server` and `TrainReservation.Client` to **Start**.
2. Press **F5**.

Or from a terminal (one terminal per app):

```bash
dotnet build TrainReservation.slnx
dotnet run --project TrainReservation.Server
dotnet run --project TrainReservation.Client
```

To try two clients at once, start a second client: `dotnet run --project TrainReservation.Client` again (or run `TrainReservation.Client/bin/Debug/net8.0-windows/TrainReservation.Client.exe` twice) and log in with a different account.

## Database setup (SQL Server + ADO.NET)

The data is stored in SQL Server through ADO.NET (`Microsoft.Data.SqlClient`, see `Services/Db.cs`).

**Automatic (default):** just run the client. On start-up it:

1. reads the connection string from `TrainReservation.Client/appsettings.json`
   (default: `Server=(localdb)\MSSQLLocalDB;Database=TrainReservationSystem;Integrated Security=true;TrustServerCertificate=true`),
2. creates the `TrainReservationSystem` database if it does not exist,
3. runs `Database/schema.sql` to create the tables (it is safe to run again),
4. fills an empty database in one transaction: with your saved JSON data if there is a `data.json`, otherwise with the demo data,
5. loads every table into the app.

**Manual (SSMS or sqlcmd):** run `CREATE DATABASE TrainReservationSystem;`, then run `Database/schema.sql` inside it, then start the app; it fills the empty tables itself.

**Another SQL Server:** change `ConnectionString` in `appsettings.json` (for example `Server=.\SQLEXPRESS;Database=TrainReservationSystem;Integrated Security=true;TrustServerCertificate=true`).

Tables: `Users`, `Stations`, `Trains`, `Trips`, `TripStops`, `Tickets`, with primary keys, foreign keys (`ON DELETE CASCADE` for a trip's stops), `UNIQUE` (username, station code, train number) and `CHECK` constraints.

All database access is **asynchronous** (`OpenAsync`, `ExecuteNonQueryAsync`, `ExecuteReaderAsync`, `BeginTransactionAsync`): the login window opens at once and shows *Loading data from the database…* while the tables load, and saves never freeze the window. The **My Tickets** search and filter run as one parameterized `SELECT` with `JOIN`s in SQL Server (`Db.SearchTicketIdsAsync`).

Every add / update / delete (stations, trains, trips, register, edit profile, book, cancel) runs as parameterized SQL inside a transaction **before** the in-memory list changes, so if the database refuses, the screen does not change either. Booking several seats is **one** transaction: all seats are saved or none. If SQL Server cannot be reached at start-up, the app shows a warning and falls back to the local JSON file.

## Sample accounts

Demo data (`Services/SampleData.cs`) is generated the first time the database is empty (the demo schedule covers 14 days before to 6 days after that day). To start over, drop the `TrainReservationSystem` database and delete `%LOCALAPPDATA%\TrainReservation\data.json`. Passwords are stored as salted PBKDF2 hashes, never as plain text. These are demo accounts only.

| Role      | Username      | Password   |
|-----------|---------------|------------|
| Admin     | `admin`       | `admin123` |
| Passenger | `abdelrahman` | `123456`   |
| Passenger | `mona`        | `123456`   |
| Passenger | `omar`        | `123456`   |

## Network: starting the server and connecting a client

**Server**

1. Run `TrainReservation.Server`.
2. Keep the port **5050** (or type another one from 1 to 65535) and click **Start**. The log shows *Server started* and the PC's network address.
3. The first time, Windows may ask to allow the server through the firewall. Allow it on private networks if clients on other PCs will connect; connections from the same PC work without it.

**Client**

1. Log in to `TrainReservation.Client` (any account) and open **Live Desk** in the sidebar.
2. Server: `127.0.0.1` when the server runs on the same PC, otherwise the server PC's IPv4 address shown in the server log (for example `192.168.1.20`). Port: the same port as the server (default `5050`).
3. Click **Connect**, type a request and press **Send** (or Enter).

**IP address and port configuration**

| Setting | Value |
|---|---|
| Protocol | TCP |
| Server listens on | all network interfaces (`IPAddress.Any`), port **5050** by default |
| Client on the same PC | `127.0.0.1` : `5050` (loopback) |
| Client on another PC | server's LAN IPv4 address : `5050` (same network, firewall allowed) |

On the server, the desk agent can **Broadcast** an announcement to every client, or select a client and **Reply to selected**. **Stop** tells every client the server is shutting down, closes the connections and frees the port; **Start** again restarts it, and clients reconnect with **Connect**.

## Where Labs 11, 12 and 13 are applied

| Lab | Concept | Where in the project |
|---|---|---|
| **Lab 11 – Multithreading and asynchronous GUI programming** | UI thread vs worker threads, `new Thread(...).Start()` | `DashboardPage.cs` → `CountdownLoop` (background thread, departure countdown) |
| | `Task`, `Task.Run`, `async` / `await`, async event handlers | `ReportsPage.cs` → `btnRefresh_Click` (report), `btnExport_Click` / `ExportAsync` (manifest export on 4 parallel tasks + async file writes) |
| | Async I/O | network (`ConnectAsync`, `ReadAsync`, `WriteAsync`), files (`WriteLineAsync`, `ReadAllTextAsync`) and database (`OpenAsync`, `ExecuteNonQueryAsync`, `ExecuteReaderAsync`) in `Services/Db.cs`, awaited from async event handlers |
| | Responsive GUI (no `Thread.Sleep`, `.Wait()` or `.Result` on the UI thread) | all long work runs in `Task.Run`, on the worker thread, or as awaited async I/O; the window can be moved and used meanwhile |
| | Thread-safe GUI updates: `InvokeRequired`, `Invoke()`, `BeginInvoke()`, `IProgress<T>` / `Progress<T>` | `DashboardPage.SetNextTitle` (`Invoke`), `LiveDeskPage.OnUi` and `ServerForm.Log` / `RefreshClients` (`BeginInvoke`), export progress (`Progress<int>`) |
| | Progress reporting | export: real percentage `ProgressBar` + status label (Ready / Processing / In progress / Completed / Cancelled / Failed) |
| | Cancellation | export: `CancellationTokenSource`, `Cancel()`, `ThrowIfCancellationRequested()`, `OperationCanceledException`, partial file deleted, can restart |
| | Synchronization / race conditions: `lock` | export: shared counter + revenue totals under `lock (sync)`; `LiveDesk` history list under `lock (historyLock)` |
| | Exception handling in background work | `try` / `catch` / `finally` in every async handler; cancellation handled apart from errors; GUI restored in `finally` |
| **Lab 12 – Basic network programming** | TCP, IP address, port, endpoint, loopback `127.0.0.1` | `TrainReservation.Server` listens on `IPAddress.Any:5050`; the client connects to `127.0.0.1:5050` or the server's LAN address |
| | `TcpListener` (`Start`, `AcceptTcpClientAsync`, `Stop`) | `ServerForm.cs` → `btnStart_Click`, `AcceptLoopAsync`, `StopServer` |
| | `TcpClient` (`ConnectAsync`, `GetStream`, `Close`) | `Services/LiveDesk.cs` → `ConnectAsync`, `Disconnect` |
| | `NetworkStream`, `ReadAsync` / `WriteAsync`, byte arrays, `Encoding.UTF8.GetBytes` / `GetString`, message framing | `Shared/Wire.cs` (4-byte length + UTF-8 body) |
| | Request / reply, echo, bidirectional | `REQ` → `ACK` (echo of the request), `HELLO` → `ACK`, `BOOKED` → `ACK`, agent `REPLY` |
| **Lab 13 – GUI-based multithreaded network application** | Server GUI: Start / Stop, port, status, connected clients, log, broadcast | `ServerForm` |
| | Client GUI: address, port, Connect / Disconnect, send, history, status | `Pages/LiveDeskPage` (sidebar → Live Desk) |
| | Multi-client: one `Task` per client, independent handling | `ServerForm.HandleClientAsync` |
| | Synchronized connected-client list; no interleaved writes | `lock (clientsLock)`; one `SemaphoreSlim` per connection (client side too) |
| | Broadcast | `ServerForm.btnBroadcast_Click` → `SendToAllAsync` |
| | Continuous async receive loop, remote-disconnect detection | `LiveDesk.ReceiveLoopAsync`, `ServerForm.HandleClientAsync` (`ReadAsync` returns 0 → closed) |
| | Graceful shutdown, validation, `SocketException` / `IOException` handling | server Stop sends `BYE` then closes everything; closing either window or logging out releases the sockets; see the tables below |

## Multithreading and asynchronous programming

| Feature | Where | What it shows |
|---|---|---|
| Report generation | `Pages/ReportsPage.cs` → `btnRefresh_Click` | `async` event handler + `Task.Run` builds the statistics and charts off the UI thread |
| Passenger manifest export | `Pages/ReportsPage.cs` → `btnExport_Click`, `ExportAsync` | Long-running CPU work (a PBKDF2 check code per ticket, ~4,600 tickets) split over up to 4 `Task.Run` workers, then the CSV is written with `StreamWriter.WriteLineAsync` |
| Progress reporting | same | `IProgress<int>` / `Progress<int>` drive a real percentage `ProgressBar` and a status label: Ready → Processing → In progress n% → Completed / Cancelled / Failed |
| Cancellation | same | `CancellationTokenSource`, `Cancel()`, `ThrowIfCancellationRequested()`, `OperationCanceledException`; the partial file is deleted, the buttons are restored and the export can be started again. Leaving the page also cancels it |
| Synchronization | same | The workers share a finished-ticket counter and the revenue-per-class totals; both are updated inside `lock (sync)` so no update is lost |
| Explicit worker `Thread` | `Pages/DashboardPage.cs` → `CountdownLoop` | `new Thread(...)` with `IsBackground` updates the passenger's "departs in hh:mm:ss" countdown every second; it updates the label through `InvokeRequired` / `Invoke()` and stops via a `CancellationToken` when the page closes |
| Thread-safe GUI updates | `LiveDeskPage.cs` `OnUi`, `ServerForm.cs` `Log` / `RefreshClients` | Network events arrive on worker threads and are passed to the UI thread with `InvokeRequired` + `BeginInvoke()`; cross-thread checking is never disabled |
| Exception handling | everywhere above | `try` / `catch` / `finally`, cancellation handled separately from errors, GUI always restored in `finally` |

## Network application (TCP client/server)

| Feature | Where |
|---|---|
| Message framing | `Shared/Wire.cs` (linked into both projects): every message is a 4-byte length followed by UTF-8 bytes (`Encoding.UTF8.GetBytes` / `GetString`), read with `ReadAsync` until complete and sent with `WriteAsync`. Messages are `TYPE|text` |
| TCP server | `TrainReservation.Server/ServerForm.cs`: `TcpListener.Start()`, `AcceptTcpClientAsync()` loop, one `Task` per client, `Stop()` |
| TCP client | `TrainReservation.Client/Services/LiveDesk.cs`: `TcpClient.ConnectAsync()`, `GetStream()`, a continuous asynchronous receive loop, `Close()` |
| Client GUI | `TrainReservation.Client/Pages/LiveDeskPage.cs`: address, port, Connect / Disconnect (also cancels a pending connect), status, history, Send |
| Server GUI | port, Start / Stop, status, connected-clients list, log, Broadcast, Reply to selected |
| Bidirectional messages | client → server: `HELLO` (who I am), `REQ` (a request), `BOOKED` (sent automatically after a booking). Server → client: `WELCOME`, `ACK` (confirmation / echo of the request), `REPLY` (agent answer to one client), `BROADCAST` (announcement to all), `BYE` (server shutting down) |
| Multi-client | any number of simultaneous clients; each is handled independently, and one leaving does not affect the others |
| Connected-client synchronization | the shared client list and id counter are protected by `lock (clientsLock)`; each client has a `SemaphoreSlim` so a reply and a broadcast never interleave their bytes on the same stream (the client does the same for its own writes) |
| Validation | empty address, port not 1–65535, empty message, sending while disconnected, starting a running server, connecting twice; buttons are enabled or disabled to match the connection state |
| Error handling | `SocketException` (server not running, wrong address, port in use), `IOException` (connection lost, server stopped), `OperationCanceledException` (10 s connect timeout, cancel, shutdown); the GUI returns to a usable state after each |
| Graceful shutdown | closing the server window stops the listener and closes all connections; logging out or closing the client disconnects and stops its receive loop |

## Project structure

```
Database/       schema.sql: SQL Server tables, keys and constraints
Shared/         Wire.cs: TCP message framing used by both apps
TrainReservation.Server/
├── ServerForm  Station Live Desk server window (TcpListener, clients list, log, broadcast)
└── Program.cs
TrainReservation.Client/
├── Forms/      Login, Register, Main window, Seat selection
├── Pages/      Dashboard, Search, My Tickets, Stations, Trains, Trips, Reports, Live Desk
├── Controls/   Custom chart and seat map controls
├── Models/     User, Station, Train, Trip, Ticket...
├── Services/   SQL Server (Db, ADO.NET), sample data, JSON fallback, password hashing, ticket printing, LiveDesk TCP client
└── UI/         Theme (colors, fonts, message helpers)
```
