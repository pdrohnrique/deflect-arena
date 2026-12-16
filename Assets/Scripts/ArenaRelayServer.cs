using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public class ArenaRelayServer : MonoBehaviour
{
    public int Port = 5001;
    public float ClientTimeoutSeconds = 5f;

    UdpClient socket;
    Thread receiveThread;
    volatile bool running;
    readonly ConcurrentQueue<RelayPacket> inbound = new ConcurrentQueue<RelayPacket>();
    IPEndPoint host;
    IPEndPoint client;
    float hostLastSeen;
    float clientLastSeen;
    bool matchReady;

    struct RelayPacket
    {
        public string Data;
        public IPEndPoint Sender;
        public RelayPacket(string data, IPEndPoint sender) { Data = data; Sender = sender; }
    }

    void Awake()
    {
        Application.runInBackground = true;
        try
        {
            socket = new UdpClient(Port);
            running = true;
            receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "DeflectArena Relay UDP" };
            receiveThread.Start();
            Debug.Log("Deflect Arena relay ouvindo UDP na porta " + Port + ". Inicie o cliente Host e depois o cliente remoto.");
        }
        catch (Exception e)
        {
            Debug.LogError("Não foi possível iniciar o relay UDP na porta " + Port + ": " + e.Message);
        }
    }

    void ReceiveLoop()
    {
        while (running)
        {
            try
            {
                var sender = new IPEndPoint(IPAddress.Any, 0);
                byte[] bytes = socket.Receive(ref sender);
                inbound.Enqueue(new RelayPacket(Encoding.UTF8.GetString(bytes), sender));
            }
            catch (SocketException) { if (!running) break; }
            catch (ObjectDisposedException) { break; }
        }
    }

    void Update()
    {
        while (inbound.TryDequeue(out var packet)) Route(packet);
        float now = Time.unscaledTime;
        bool lostPeer = false;
        if (host != null && now - hostLastSeen > ClientTimeoutSeconds)
        {
            host = null;
            lostPeer = true;
            Debug.Log("Cliente Host desconectado do relay.");
        }
        if (client != null && now - clientLastSeen > ClientTimeoutSeconds)
        {
            client = null;
            lostPeer = true;
            Debug.Log("Cliente remoto desconectado do relay.");
        }
        if (lostPeer && matchReady) SetWaiting();
    }

    void Route(RelayPacket packet)
    {
        string data = packet.Data;
        IPEndPoint sender = packet.Sender;
        if (data == "HELLO|HOST" || data == "PING|HOST") { Register(ref host, sender, "HOST"); return; }
        if (data == "HELLO|CLIENT" || data == "PING|CLIENT") { Register(ref client, sender, "CLIENT"); return; }

        if (host != null && host.Equals(sender))
        {
            hostLastSeen = Time.unscaledTime;
            if (data.StartsWith("S|") && client != null) Send(client, data);
            return;
        }
        if (client != null && client.Equals(sender))
        {
            clientLastSeen = Time.unscaledTime;
            if (data.StartsWith("I|") && host != null) Send(host, data);
        }
    }

    void Register(ref IPEndPoint slot, IPEndPoint sender, string role)
    {
        if (slot != null && !slot.Equals(sender)) { Send(sender, "BUSY"); return; }
        bool wasEmpty = slot == null;
        slot = sender;
        if (role == "HOST") hostLastSeen = Time.unscaledTime;
        else clientLastSeen = Time.unscaledTime;
        if (wasEmpty) Debug.Log("Cliente " + role + " conectado ao relay: " + sender);
        if (host != null && client != null)
        {
            Send(sender, "WELCOME|" + role);
            if (!matchReady)
            {
                matchReady = true;
                Send(host, "MATCH_READY");
                Send(client, "MATCH_READY");
                Debug.Log("Host e Cliente conectados. Partida liberada.");
            }
            else Send(sender, "MATCH_READY");
        }
        else
        {
            Send(sender, "WELCOME|" + role);
            Send(sender, "WAITING");
        }
    }

    void SetWaiting()
    {
        matchReady = false;
        if (host != null) Send(host, "WAITING");
        if (client != null) Send(client, "WAITING");
    }

    void Send(IPEndPoint target, string data)
    {
        if (target == null || socket == null || !running) return;
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(data);
            socket.Send(bytes, bytes.Length, target);
        }
        catch (SocketException) { }
    }

    void OnDestroy() { Close(); }
    void OnApplicationQuit() { Close(); }

    void Close()
    {
        running = false;
        try { socket?.Close(); } catch { }
        try { if (receiveThread != null && receiveThread.IsAlive && Thread.CurrentThread != receiveThread) receiveThread.Join(500); } catch { }
        socket = null;
        receiveThread = null;
    }
}
