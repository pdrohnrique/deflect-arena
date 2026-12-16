using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using UnityEngine;

public class ArenaNetwork : MonoBehaviour
{
    public static ArenaNetwork Instance { get; private set; }
    public bool Connected { get; private set; }
    public bool MatchReady { get; private set; }
    public bool IsHost => ArenaSession.IsHost;
    public string Status { get; private set; } = "";
    public string RemoteIP { get; private set; }
    UdpClient socket; Thread receiveThread; volatile bool running;
    readonly ConcurrentQueue<string> inbound = new ConcurrentQueue<string>();
    IPEndPoint peer; float sendTimer;
    const int Port = 5001;
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;

    void Awake()
    {
        Application.runInBackground = true;
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; DontDestroyOnLoad(gameObject); Open();
    }
    void Open()
    {
        try
        {
            socket = new UdpClient(0);
            peer = new IPEndPoint(IPAddress.Parse(ArenaSession.ServerIP), Port);
            RemoteIP = ArenaSession.ServerIP;
            Status = IsHost ? "Conectando ao servidor local..." : "Conectando ao servidor...";
            running = true; receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "DeflectArena UDP" }; receiveThread.Start();
        }
        catch (Exception e) { Status = "Falha de rede: " + e.Message; }
    }
    void ReceiveLoop()
    {
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try { byte[] b = socket.Receive(ref any); inbound.Enqueue(Encoding.UTF8.GetString(b) + "\n" + any.Address + ":" + any.Port); }
            catch (SocketException) { if (!running) break; }
            catch (ObjectDisposedException) { break; }
        }
    }
    void Update()
    {
        while (inbound.TryDequeue(out var msg)) Process(msg);
        if (!running || socket == null) return;
        sendTimer += Time.unscaledDeltaTime;
        if (sendTimer >= (Connected ? 1f : .25f))
        {
            sendTimer = 0;
            string role = IsHost ? "HOST" : "CLIENT";
            Send(peer, (Connected ? "PING|" : "HELLO|") + role);
        }
    }
    void Process(string packet)
    {
        int split = packet.LastIndexOf('\n'); if (split < 0) return;
        string data = packet.Substring(0, split), sender = packet.Substring(split + 1);
        if (!TryEndpoint(sender, out var from)) return;
        if (peer == null || !peer.Address.Equals(from.Address) || peer.Port != from.Port) return;
        if (data == "BUSY") { Connected = false; MatchReady = false; Status = "Servidor já está com dois jogadores"; return; }
        string role = IsHost ? "HOST" : "CLIENT";
        if (data == "WELCOME|" + role)
        {
            Connected = true;
            Status = IsHost ? "Servidor conectado; aguardando o Cliente" : "Servidor conectado; aguardando o Host";
        }
        else if (data == "MATCH_READY")
        {
            Connected = true;
            MatchReady = true;
            Status = "Host e Cliente conectados";
        }
        else if (data == "WAITING")
        {
            MatchReady = false;
            Status = IsHost ? "Aguardando o Cliente conectar..." : "Aguardando o Host conectar...";
        }
        else if (IsHost && data.StartsWith("I|"))
        {
            ArenaGameManager.Instance?.ReceiveClientInput(data);
        }
        else if (!IsHost && data.StartsWith("S|"))
        {
            Connected = true;
            Status = "Conectado ao servidor";
            ArenaGameManager.Instance?.ApplySnapshot(data);
        }
    }
    bool TryEndpoint(string s, out IPEndPoint ep)
    {
        ep = null; int p = s.LastIndexOf(':'); if (p < 0 || !IPAddress.TryParse(s.Substring(0, p), out var a) || !int.TryParse(s.Substring(p + 1), out int port)) return false;
        ep = new IPEndPoint(a, port); return true;
    }
    public void SendInput(Vector2 movement, float angle, bool fire, bool melee)
    { if (!IsHost && MatchReady && peer != null) Send(peer, string.Join("|", "I", F(movement.x), F(movement.y), F(angle), fire ? "1" : "0", melee ? "1" : "0")); }
    public void SendSnapshot(string payload) { if (IsHost && MatchReady && peer != null) Send(peer, payload); }
    public void Send(IPEndPoint target, string text)
    { if (target == null || socket == null || !running) return; try { byte[] b = Encoding.UTF8.GetBytes(text); socket.Send(b, b.Length, target); } catch (SocketException) { } }
    public static string F(float v) => v.ToString("R", CI);
    public static float Parse(string v) => float.Parse(v, NumberStyles.Float, CI);
    public static void ShutdownAll() { if (Instance != null) { var old = Instance; old.Close(); Destroy(old.gameObject); } }
    void Close()
    {
        running = false; Connected = false; MatchReady = false;
        try { socket?.Close(); } catch { }
        try { if (receiveThread != null && receiveThread.IsAlive && Thread.CurrentThread != receiveThread) receiveThread.Join(500); } catch { }
        socket = null; receiveThread = null;
        if (Instance == this) Instance = null;
    }
    void OnDestroy() { Close(); }
    void OnApplicationQuit() { Close(); }
}
