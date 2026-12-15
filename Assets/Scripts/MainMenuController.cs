using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public static class ArenaSession
{
    public static bool IsHost;
    public static string ServerIP = "127.0.0.1";
}

public class MainMenuController : MonoBehaviour
{
    public TMP_InputField IPInput;
    public void StartHost() { ArenaSession.IsHost = true; ArenaSession.ServerIP = "127.0.0.1"; SceneManager.LoadScene("ArenaScene"); }
    public void Join(string ip) { ArenaSession.IsHost = false; ArenaSession.ServerIP = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim(); SceneManager.LoadScene("ArenaScene"); }
    public void JoinClient() { Join(IPInput != null ? IPInput.text : "127.0.0.1"); }
    public void ReturnToMenu() { ArenaNetwork.ShutdownAll(); SceneManager.LoadScene("MainMenu"); }
}
