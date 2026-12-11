using System.Buffers.Binary; // read/write a 4-byte number in a fixed byte order
using System.Diagnostics; // Debug.Assert for the self check
using System.Text; // Encoding.UTF8

namespace TrainReservation.Shared; // code shared by the client app and the server app (the file is linked into both projects)

/// <summary>
/// Message framing over TCP. TCP is a byte stream with no message boundaries, so every message is sent as
/// [4-byte length][that many UTF-8 bytes]. The reader first reads the length, then exactly that many bytes.
/// A message is "TYPE|text", for example "REQ|Is train 905 on time?".
/// </summary>
public static class Wire // helper class for sending and receiving one message
{
    public const int DefaultPort = 5050; // the port the server listens on by default
    public const int MaxMessageBytes = 64 * 1024; // refuse bigger messages: protects against a broken or hostile peer

    /// <summary>Sends one message. Pass the NetworkStream from TcpClient.GetStream().</summary>
    public static async Task WriteAsync(Stream stream, string message, CancellationToken token) // send one message
    {
        byte[] body = Encoding.UTF8.GetBytes(message); // encode the text to bytes (UTF-8 also handles Arabic text)
        if (body.Length > MaxMessageBytes) throw new ArgumentException("The message is too long."); // too big to send
        byte[] frame = new byte[4 + body.Length]; // room for the length + the text
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length); // the first 4 bytes hold the length
        body.CopyTo(frame, 4); // the text bytes come after the length
        await stream.WriteAsync(frame, token); // send the whole frame with one asynchronous write
    }

    /// <summary>Reads one message. Returns null when the other side closed the connection normally.</summary>
    public static async Task<string> ReadAsync(Stream stream, CancellationToken token) // receive one message
    {
        byte[] header = new byte[4]; // buffer for the length
        if (!await ReadExactlyAsync(stream, header, token)) return null; // the other side closed the connection
        int length = BinaryPrimitives.ReadInt32BigEndian(header); // how many bytes the text has
        if (length < 0 || length > MaxMessageBytes) throw new IOException($"Invalid message length {length}."); // garbage on the line
        byte[] body = new byte[length]; // buffer for the text
        if (!await ReadExactlyAsync(stream, body, token)) throw new IOException("The connection closed in the middle of a message."); // cut off
        return Encoding.UTF8.GetString(body); // decode the bytes back to text
    }

    /// <summary>Splits "TYPE|text" into its two parts.</summary>
    public static (string Type, string Text) Parse(string message) // split a message into type and text
    {
        int bar = message.IndexOf('|'); // position of the first separator
        return bar < 0 ? (message, "") : (message[..bar], message[(bar + 1)..]); // the text itself may contain more '|'
    }

    // TCP can deliver one message in several pieces, so keep reading until the buffer is full
    static async Task<bool> ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken token) // fill the whole buffer
    {
        int read = 0; // bytes read so far
        while (read < buffer.Length) // until the buffer is full
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read), token); // wait for more bytes without blocking a thread
            if (n == 0) // 0 bytes means the other side closed the connection
            {
                if (read == 0) return false; // closed cleanly between two messages
                throw new IOException("The connection closed in the middle of a message."); // closed halfway through
            }
            read += n; // count the bytes we got
        }
        return true; // the buffer is full
    }

    [Conditional("DEBUG")] // runs only in debug builds
    public static void SelfCheck() => _ = Task.Run(async () => // check that framing keeps messages apart and survives UTF-8
    {
        // runs on a worker thread and is awaited there, so the UI thread never waits for it
        var ms = new MemoryStream(); // in-memory stream instead of a network connection
        await WriteAsync(ms, "REQ|hello", default); // first message
        await WriteAsync(ms, "BROADCAST|القطار متأخر 10 دقائق", default); // second message, Arabic text
        ms.Position = 0; // read from the start
        Debug.Assert(await ReadAsync(ms, default) == "REQ|hello", "first frame"); // messages come back one by one
        Debug.Assert(Parse(await ReadAsync(ms, default)) == ("BROADCAST", "القطار متأخر 10 دقائق"), "second frame + UTF-8"); // not glued together
        Debug.Assert(await ReadAsync(ms, default) == null, "end of stream = closed"); // nothing left = connection closed
    });
}
