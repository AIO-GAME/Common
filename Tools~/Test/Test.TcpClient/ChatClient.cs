/*|============|*|
|*|Author:     |*| Star fire
|*|Date:       |*| 2023-11-07
|*|E-Mail:     |*| xinansky99@foxmail.com
|*|============|*/

using System;
using System.Net.Sockets;
using System.IO;
using System.Threading;
using AIO;
using TcpClient = AIO.Net.TcpClient;

public class ChatClient : TcpClient
{
    private readonly AIO.Net.TcpTextFrames frames = new AIO.Net.TcpTextFrames();

    public ChatClient(string address, int port) : base(address, port)
    {
    }

    public void DisconnectAndStop()
    {
        _stop = true;
        DisconnectAsync();
        while (IsConnected) Thread.Yield();
    }

    protected override void OnConnected()
    {
        Console.WriteLine($"Chat TCP client connected a new session with Id {Id}");
    }

    protected override void OnDisconnected()
    {
        if (!frames.Finish()) Console.Error.WriteLine("Disconnected during a text frame.");
        Console.WriteLine($"Chat TCP client disconnected a session with Id {Id}");

        // Wait for a while...
        Thread.Sleep(1000);

        // Try to connect again
        if (!_stop)
            ConnectAsync();
    }

    protected override void OnReceived(byte[] buffer, int offset, int size)
    {
        try { frames.Append(buffer, offset, size, Console.WriteLine); }
        catch (InvalidDataException error)
        {
            Console.Error.WriteLine(error.Message);
            DisconnectAsync();
        }
    }

    protected override void OnError(SocketError error)
    {
        Console.WriteLine($"Chat TCP client caught an error with code {error}");
    }

    private bool _stop;
}