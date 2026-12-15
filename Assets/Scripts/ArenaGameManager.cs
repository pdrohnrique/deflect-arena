using UnityEngine;
using UnityEngine.SceneManagement;
using System.Globalization;
using System.Collections.Generic;

public class ArenaGameManager : MonoBehaviour
{
    public static ArenaGameManager Instance { get; private set; }
    public ArenaPlayerController P1, P2; public Rect Bounds = new Rect(-7.5f,-4.25f,15f,8.5f);
    public bool RoundActive { get; private set; }
    public int Score1, Score2, Round = 1;
    float snapshotTimer, roundPause; bool ended;
    string latestClientInput;
    readonly Dictionary<int,GameObject> replicatedProjectiles=new Dictionary<int,GameObject>();
    int lastSwing1,lastSwing2;
    void Awake() { Instance = this; Application.runInBackground = true; }
    void Start() { ArenaNetwork network = FindObjectOfType<ArenaNetwork>(); if (network == null) new GameObject("ArenaNetwork").AddComponent<ArenaNetwork>(); }
    void Update()
    {
        var net = ArenaNetwork.Instance;
        if (net == null || !net.Connected) { RoundActive = false; return; }
        if (ended) { RoundActive=false; if(ArenaSession.IsHost){snapshotTimer+=Time.deltaTime;if(snapshotTimer>=1f/30f){snapshotTimer=0;net.SendSnapshot(Snapshot());}} return; }
        if (roundPause > 0) { roundPause -= Time.deltaTime; if (roundPause <= 0) ResetRound(); }
        else RoundActive = true;
        if (ArenaSession.IsHost)
        {
            if (latestClientInput != null) ApplyInput(latestClientInput);
            snapshotTimer += Time.deltaTime;
            if (snapshotTimer >= 1f/30f) { snapshotTimer = 0; net.SendSnapshot(Snapshot()); }
        }
        else net.SendInput(P2 ? (Vector2)P2.transform.position : Vector2.zero, P2 ? Mathf.Atan2(P2.AimDirection.y,P2.AimDirection.x) : 0, P2 && P2.FireIntent, P2 && P2.MeleeIntent);
    }
    public void ReceiveClientInput(string packet) { latestClientInput = packet; }
    void ApplyInput(string data)
    {
        var s=data.Split('|'); if (s.Length<6 || P2==null)return;
        try { P2.transform.position=Vector2.Lerp(P2.transform.position,new Vector2(ArenaNetwork.Parse(s[1]),ArenaNetwork.Parse(s[2])),.65f); P2.SetRemoteAim(ArenaNetwork.Parse(s[3])); if(s[4]=="1") P2.RemoteFire(); if(s[5]=="1") P2.RemoteMelee(); } catch { }
    }
    string Snapshot()
    {
        var bullets=new List<string>();foreach(var shot in FindObjectsOfType<ArenaProjectile>())if(shot&&shot.Authoritative)bullets.Add(string.Join(",",shot.NetworkId,shot.Owner,ArenaNetwork.F(shot.transform.position.x),ArenaNetwork.F(shot.transform.position.y),ArenaNetwork.F(shot.Direction.x),ArenaNetwork.F(shot.Direction.y)));
        int swing1=P1?P1.SwingSequence:0,swing2=P2?P2.SwingSequence:0;
        return string.Join("|", "S", Round, Score1, Score2, P1?P1.HP:3, P2?P2.HP:3, ArenaNetwork.F(P1?P1.Energy:1), ArenaNetwork.F(P2?P2.Energy:1), ArenaNetwork.F(P1?P1.transform.position.x:0), ArenaNetwork.F(P1?P1.transform.position.y:0), ArenaNetwork.F(P2?P2.transform.position.x:0), ArenaNetwork.F(P2?P2.transform.position.y:0), RoundActive?"1":"0", ended?"1":"0", swing1, swing2, string.Join(";",bullets));
    }
    public void ApplySnapshot(string data)
    {
        var s=data.Split('|'); if(s.Length<17)return;
        try
        {
            Round=int.Parse(s[1]);Score1=int.Parse(s[2]);Score2=int.Parse(s[3]);
            if(P1){int hp=int.Parse(s[4]);if(hp<P1.HP)P1.ReplicateDamage(hp);else P1.HP=hp;P1.Energy=ArenaNetwork.Parse(s[6]);P1.transform.position=new Vector3(ArenaNetwork.Parse(s[8]),ArenaNetwork.Parse(s[9]),0);}
            if(P2){int hp=int.Parse(s[5]);if(hp<P2.HP)P2.ReplicateDamage(hp);else P2.HP=hp;P2.Energy=ArenaNetwork.Parse(s[7]);P2.transform.position=Vector2.Lerp(P2.transform.position,new Vector2(ArenaNetwork.Parse(s[10]),ArenaNetwork.Parse(s[11])),.25f);}
            int sw1=int.Parse(s[14]),sw2=int.Parse(s[15]);if(P1&&sw1>lastSwing1)P1.ReplicateSwing();if(P2&&sw2>lastSwing2)P2.ReplicateSwing();lastSwing1=sw1;lastSwing2=sw2;
            SyncProjectiles(s[16]);RoundActive=s[12]=="1";ended=s[13]=="1";
        }catch{}
    }
    void SyncProjectiles(string payload)
    {
        var seen=new HashSet<int>();if(!string.IsNullOrEmpty(payload))foreach(var row in payload.Split(';'))
        {
            var f=row.Split(',');if(f.Length!=6)continue;int id=int.Parse(f[0]),owner=int.Parse(f[1]);seen.Add(id);
            if(!replicatedProjectiles.TryGetValue(id,out var go)||!go){go=new GameObject("RemoteLaser");var sr=go.AddComponent<SpriteRenderer>();sr.sprite=P1&&P1.Body?P1.Body.sprite:null;sr.color=new Color(.65f,.65f,.65f,1);go.transform.localScale=new Vector3(.18f,.1f,1);var shot=go.AddComponent<ArenaProjectile>();shot.Init(Vector2.right,owner,false);shot.NetworkId=id;shot.ReplicatedOnly=true;replicatedProjectiles[id]=go;}
            go.transform.position=new Vector3(ArenaNetwork.Parse(f[2]),ArenaNetwork.Parse(f[3]),0);var projectile=go.GetComponent<ArenaProjectile>();projectile.Direction=new Vector2(ArenaNetwork.Parse(f[4]),ArenaNetwork.Parse(f[5]));
        }
        var stale=new List<int>();foreach(var pair in replicatedProjectiles)if(!seen.Contains(pair.Key)){if(pair.Value)Destroy(pair.Value);stale.Add(pair.Key);}foreach(int id in stale)replicatedProjectiles.Remove(id);
    }
    public void SpawnProjectile(ArenaPlayerController from, Vector2 dir)
    {
        if (!ArenaSession.IsHost) return;
        var g = new GameObject("Laser"); g.transform.position=from.transform.position+(Vector3)(dir*.75f); var sr=g.AddComponent<SpriteRenderer>(); sr.sprite=from.Body?from.Body.sprite:null; sr.color=new Color(.65f,.65f,.65f,1); g.transform.localScale=new Vector3(.18f,.1f,1); g.AddComponent<CircleCollider2D>().isTrigger=true; g.AddComponent<ArenaProjectile>().Init(dir,from.PlayerIndex);
    }
    public void Damage(int player) { var p=player==1?P1:P2; if(p==null || p.Invulnerable)return; p.TakeDamage(); if(p.HP<=0) RoundWon(player==1?2:1); }
    public void MeleeHit(int player, Vector2 pos)
    {
        if(!ArenaSession.IsHost)return;
        var target=player==1?P2:P1; var source=player==1?P1:P2;
        if(target && source && Vector2.Distance(pos,target.transform.position)<.65f) Damage(target.PlayerIndex);
    }
    void RoundWon(int winner)
    {
        RoundActive=false; if(winner==1)Score1++;else Score2++; roundPause=1.5f;
        if(Score1>=2 || Score2>=2) ended=true;
    }
    void ResetRound()
    {
        if(ended)return; Round++; if(P1){P1.transform.position=new Vector3(-4,0,0);P1.HP=3;P1.Energy=1;} if(P2){P2.transform.position=new Vector3(4,0,0);P2.HP=3;P2.Energy=1;} RoundActive=true;
    }
    public void Rematch() { if (!ArenaSession.IsHost)return; Score1=Score2=0;Round=1;ended=false;roundPause=0;ResetRound(); }
    public void GoMenu() { ArenaNetwork.ShutdownAll(); SceneManager.LoadScene("MainMenu"); }
    void OnDestroy(){if(Instance==this)Instance=null;}
}
