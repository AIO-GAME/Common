/*|============|*|
|*|Author:     |*| Star fire
|*|Date:       |*| 2023-11-07
|*|E-Mail:     |*| xinansky99@foxmail.com
|*|============|*/

using System;
using System.Text;
using System.Net;
using System.Net.Sockets;
using AIO.Net;

public class EchoServer : UdpServer
{
    public EchoServer(IPAddress address, int port) : base(address, port)
    {
    }

    protected override void OnStarted()
    {
        // Start receive datagrams
        ReceiveAsync();
    }

    protected override void OnReceived(EndPoint endpoint, byte[] buffer, int offset, int size)
    {
        Console.WriteLine("Incoming: {0}", Encoding.UTF8.GetString(buffer, offset, size));

        // Echo the message back to the sender
        this.Endpoint = endpoint;
        this.SendAsync(buffer, offset, size);
    }

    protected override void OnSent(EndPoint endpoint, int sent)
    {
        // Continue receive datagrams
        ReceiveAsync();
    }

    protected override void OnError(SocketError error)
    {
        Console.WriteLine($"Echo UDP server caught an error with code {error}");
    }
}