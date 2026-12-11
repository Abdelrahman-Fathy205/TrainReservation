-- Train Reservation System - database schema (SQL Server)
--
-- The app runs this script by itself on start-up (it creates the database first), so normally
-- there is nothing to do by hand. To set the database up manually instead (SSMS or sqlcmd):
--   1. CREATE DATABASE TrainReservationSystem;
--   2. Run this whole script inside that database.
--   3. Start the app: it fills the empty tables with the demo data (or your saved JSON data).
-- Every statement is guarded, so running the script again is safe.

IF OBJECT_ID('dbo.Users') IS NULL
CREATE TABLE dbo.Users (
    Id           INT            NOT NULL PRIMARY KEY,
    Username     NVARCHAR(50)   NOT NULL,           -- '' for the "Other passengers" demo account, which cannot log in
    FullName     NVARCHAR(100)  NOT NULL,
    Email        NVARCHAR(100)  NOT NULL,
    Phone        NVARCHAR(20)   NOT NULL,
    PasswordHash NVARCHAR(200)  NOT NULL,           -- PBKDF2 "iterations.salt.hash", never the password itself
    Role         INT            NOT NULL CHECK (Role IN (0, 1)),   -- 0 = Admin, 1 = Passenger
    CONSTRAINT UQ_Users_Username UNIQUE (Username)
);

IF OBJECT_ID('dbo.Stations') IS NULL
CREATE TABLE dbo.Stations (
    Id    INT            NOT NULL PRIMARY KEY,
    Code  NVARCHAR(3)    NOT NULL,
    Name  NVARCHAR(100)  NOT NULL,
    City  NVARCHAR(100)  NOT NULL,
    CONSTRAINT UQ_Stations_Code UNIQUE (Code)
);

IF OBJECT_ID('dbo.Trains') IS NULL
CREATE TABLE dbo.Trains (
    Id             INT            NOT NULL PRIMARY KEY,
    Number         NVARCHAR(10)   NOT NULL,
    Name           NVARCHAR(100)  NOT NULL,
    FirstCoaches   INT            NOT NULL CHECK (FirstCoaches >= 0),
    SecondCoaches  INT            NOT NULL CHECK (SecondCoaches >= 0),
    EconomyCoaches INT            NOT NULL CHECK (EconomyCoaches >= 0),
    SeatsPerCoach  INT            NOT NULL CHECK (SeatsPerCoach > 0),
    CONSTRAINT UQ_Trains_Number UNIQUE (Number)
);

IF OBJECT_ID('dbo.Trips') IS NULL
CREATE TABLE dbo.Trips (
    Id        INT        NOT NULL PRIMARY KEY,
    TrainId   INT        NOT NULL REFERENCES dbo.Trains(Id),
    Departure DATETIME2  NOT NULL
);

-- the stations of a trip, in order (Seq 0 = first station)
IF OBJECT_ID('dbo.TripStops') IS NULL
CREATE TABLE dbo.TripStops (
    TripId    INT  NOT NULL REFERENCES dbo.Trips(Id) ON DELETE CASCADE,
    Seq       INT  NOT NULL,
    StationId INT  NOT NULL REFERENCES dbo.Stations(Id),
    Km        INT  NOT NULL CHECK (Km >= 0),        -- distance from the first station
    Minutes   INT  NOT NULL CHECK (Minutes >= 0),   -- time from the departure
    PRIMARY KEY (TripId, Seq)
);

-- FromSeq / ToSeq point at TripStops.Seq of the same trip
IF OBJECT_ID('dbo.Tickets') IS NULL
CREATE TABLE dbo.Tickets (
    Id          INT            NOT NULL PRIMARY KEY,
    TripId      INT            NOT NULL REFERENCES dbo.Trips(Id),
    PassengerId INT            NOT NULL REFERENCES dbo.Users(Id),
    FromSeq     INT            NOT NULL,
    ToSeq       INT            NOT NULL,
    Class       INT            NOT NULL CHECK (Class IN (0, 1, 2)),   -- 0 = First, 1 = Second, 2 = Economy
    Coach       INT            NOT NULL CHECK (Coach > 0),
    Seat        INT            NOT NULL CHECK (Seat > 0),
    Price       DECIMAL(10, 2) NOT NULL CHECK (Price >= 0),
    BookedAt    DATETIME2      NOT NULL,
    CHECK (FromSeq < ToSeq)
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Tickets_Trip')
CREATE INDEX IX_Tickets_Trip ON dbo.Tickets(TripId, Class, Coach, Seat);   -- seat-availability lookups
