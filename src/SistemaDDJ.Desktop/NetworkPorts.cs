using System.Net;
using System.Net.Sockets;

namespace SistemaDDJ.Desktop;

public static class NetworkPorts
{
    public static bool IsFree(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    public static int FindFree(int startPort)
    {
        for (var port = startPort; port < startPort + 200; port++)
        {
            if (IsFree(port)) return port;
        }

        throw new InvalidOperationException(
            $"No se encontró un puerto local libre a partir de {startPort}.");
    }
}
