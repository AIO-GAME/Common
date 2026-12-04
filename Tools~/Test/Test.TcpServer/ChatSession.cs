/*|============|*|
|*|Author:     |*| Star fire
|*|Date:       |*| 2023-11-07
|*|E-Mail:     |*| xinansky99@foxmail.com
|*|============|*/

using System;
using System.Net.Sockets;
using System.IO;
using AIO;
using AIO.Net;

internal class ChatSession : TcpSession
{
    private readonly AIO.Net.TcpTextFrames frames = new AIO.Net.TcpTextFrames();

    public ChatSession(TcpServer server) :
        base(server)
    {
    }

    protected override void OnConnected()
    {
        Console.WriteLine($"Chat TCP session with Id {Id} connected!");

        // Send invite message
        const string message = "Hello from TCP chat! Please send a message or '!' to disconnect the client!";
        SendAsync(TcpTextFrames.Encode(message).ToArray());
    }

    protected override void OnDisconnected()
    {
        if (!frames.Finish()) Console.Error.WriteLine("Disconnected during a text frame.");
        Console.WriteLine($"Chat TCP session with Id {Id} disconnected!");
    }

    protected override void OnReceived(byte[] buffer, int offset, int size)
    {
        try { frames.Append(buffer, offset, size, OnMessage); }
        catch (InvalidDataException error)
        {
            Console.Error.WriteLine(error.Message);
            Disconnect();
        }
    }

    private void OnMessage(string message)
    {
        if (!IsConnected) return;
        Console.WriteLine("Incoming: {0}", message);
        Server.Multicast(TcpTextFrames.Encode(message));
        if (message == "!") Disconnect();
    }

    protected override void OnError(SocketError error)
    {
        Console.WriteLine($"Chat TCP session caught an error with code {error}");
    }
}