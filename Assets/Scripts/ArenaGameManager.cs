using UnityEngine;
using UnityEngine.SceneManagement;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine.Pool;
using UnityEngine.InputSystem;

public class ArenaGameManager : MonoBehaviour
{
    public static ArenaGameManager Instance { get; private set; }
    public ArenaPlayerController P1, P2;
    public GameObject ProjectileMarkPrefab, ProjectileNativoPrefab;
    public GameObject ImpactMarkPrefab, ImpactNativoPrefab, DeathMarkPrefab, DeathNativoPrefab;
    public bool OfflineTestMode;
    public bool IsAuthority => OfflineTestMode || ArenaSession.IsHost;
    public ArenaPlayerController OfflineControlledPlayer { get; private set; }
    public bool RoundActive { get; private set; }
    public int Score1, Score2, Round = 1;
    float snapshotTimer, roundPause; bool ended;
    string latestClientInput;
    readonly Dictionary<int,GameObject> replicatedProjectiles=new Dictionary<int,GameObject>();
    readonly Queue<string> effectEventJournal=new Queue<string>();
    int nextEffectEventId;
    int lastSeenEffectEventId;
    int lastSwing1,lastSwing2;
    int lastAppliedRound = -1;
    bool lastSnapshotEnded;
    Vector3 p1SpawnPosition, p2SpawnPosition;
    void Awake()
    {
        Instance = this; Application.runInBackground = true;
        p1SpawnPosition = P1 ? P1.transform.position : new Vector3(-4,0,0);
        p2SpawnPosition = P2 ? P2.transform.position : new Vector3(4,0,0);
    }
    void Start()
    {
        if (OfflineTestMode)
        {
            SetOfflineControlledPlayer(P1);
            RoundActive = true;
            return;
        }
        if (P1 != null) P1.SetLocalControl(ArenaSession.IsHost);
        if (P2 != null) P2.SetLocalControl(!ArenaSession.IsHost);
        ArenaNetwork network = FindAnyObjectByType<ArenaNetwork>(); if (network == null) new GameObject("ArenaNetwork").AddComponent<ArenaNetwork>();
    }
    void Update()
    {
        if (OfflineTestMode)
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ToggleOfflineControlledPlayer();
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Rematch();
            if (!ended && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) Damage(OfflineControlledPlayer ? OfflineControlledPlayer.PlayerIndex : 1);
            if (ended) { RoundActive = false; return; }
            if (roundPause > 0) { roundPause -= Time.deltaTime; if (roundPause <= 0) ResetRound(); }
            else RoundActive = true;
            return;
        }
        var net = ArenaNetwork.Instance;
        if (net == null || !net.MatchReady)
        {
            RoundActive = false;
            latestClientInput = null;
            if (ArenaSession.IsHost && P2 != null) { P2.SetMove(Vector2.zero); P2.RemoteFire(false); }
            return;
        }
        if (ended) { RoundActive=false; if(ArenaSession.IsHost){snapshotTimer+=Time.deltaTime;if(snapshotTimer>=1f/30f){snapshotTimer=0;net.SendSnapshot(Snapshot());}} return; }
        if (roundPause > 0) { roundPause -= Time.deltaTime; if (roundPause <= 0) ResetRound(); }
        else RoundActive = true;
        if (ArenaSession.IsHost)
        {
            if (latestClientInput != null) ApplyInput(latestClientInput);
            snapshotTimer += Time.deltaTime;
            if (snapshotTimer >= 1f/30f) { snapshotTimer = 0; net.SendSnapshot(Snapshot()); }
        }
        else net.SendInput(P2 ? P2.MoveIntent : Vector2.zero, P2 ? Mathf.Atan2(P2.AimDirection.y,P2.AimDirection.x) : 0, P2 && P2.FireIntent, P2 && P2.MeleeIntent);
    }
    void ToggleOfflineControlledPlayer()
    {
        if (!OfflineTestMode || P1 == null || P2 == null) return;
        SetOfflineControlledPlayer(OfflineControlledPlayer == P1 ? P2 : P1);
    }
    void SetOfflineControlledPlayer(ArenaPlayerController player)
    {
        if (player == null) return;
        OfflineControlledPlayer = player;
        if (P1 != null) P1.SetLocalControl(player == P1);
        if (P2 != null) P2.SetLocalControl(player == P2);
    }
    public void ReceiveClientInput(string packet) { latestClientInput = packet; }
    void ApplyInput(string data)
    {
        var s=data.Split('|'); if (s.Length<6 || P2==null)return;
        try { P2.SetMove(new Vector2(ArenaNetwork.Parse(s[1]),ArenaNetwork.Parse(s[2]))); P2.SetRemoteAim(ArenaNetwork.Parse(s[3])); P2.RemoteFire(s[4]=="1"); if(s[5]=="1") P2.RemoteMelee(); } catch { }
    }
    string Snapshot()
    {
        var bullets=new List<string>();foreach(var shot in FindObjectsByType<ArenaProjectile>())if(shot&&shot.Authoritative)bullets.Add(string.Join(",",shot.NetworkId,shot.Owner,ArenaNetwork.F(shot.transform.position.x),ArenaNetwork.F(shot.transform.position.y),ArenaNetwork.F(shot.Direction.x),ArenaNetwork.F(shot.Direction.y)));
        int swing1=P1?P1.SwingSequence:0,swing2=P2?P2.SwingSequence:0;
        float aim1=P1?Mathf.Atan2(P1.AimDirection.y,P1.AimDirection.x):0;
        float aim2=P2?Mathf.Atan2(P2.AimDirection.y,P2.AimDirection.x):0;
        return string.Join("|", "S", Round, Score1, Score2, P1?P1.HP:3, P2?P2.HP:3, ArenaNetwork.F(P1?P1.Energy:1), ArenaNetwork.F(P2?P2.Energy:1), ArenaNetwork.F(P1?P1.transform.position.x:0), ArenaNetwork.F(P1?P1.transform.position.y:0), ArenaNetwork.F(P2?P2.transform.position.x:0), ArenaNetwork.F(P2?P2.transform.position.y:0), RoundActive?"1":"0", ended?"1":"0", swing1, swing2, string.Join(";",bullets), string.Join(";",effectEventJournal), ArenaNetwork.F(aim1), ArenaNetwork.F(aim2));
    }
    public void ApplySnapshot(string data)
    {
        var s=data.Split('|'); if(s.Length<20)return;
        try
        {
            Round=int.Parse(s[1]);Score1=int.Parse(s[2]);Score2=int.Parse(s[3]);
            bool newRound=Round!=lastAppliedRound || (lastSnapshotEnded && s[13]!="1");
            if(P1){int hp=int.Parse(s[4]);P1.ReplicateDamage(hp);P1.Energy=ArenaNetwork.Parse(s[6]);P1.transform.position=new Vector3(ArenaNetwork.Parse(s[8]),ArenaNetwork.Parse(s[9]),0);P1.SetRemoteAim(ArenaNetwork.Parse(s[18]));}
            if(P2){int hp=int.Parse(s[5]);P2.ReplicateDamage(hp);P2.Energy=ArenaNetwork.Parse(s[7]);var pos=new Vector2(ArenaNetwork.Parse(s[10]),ArenaNetwork.Parse(s[11]));if(newRound||s[12]!="1")P2.transform.position=new Vector3(pos.x,pos.y,0);else P2.MoveWithCollisions((pos-(Vector2)P2.transform.position)*.25f);P2.SetRemoteAim(ArenaNetwork.Parse(s[19]));}
            lastAppliedRound=Round;
            lastSnapshotEnded=s[13]=="1";
            int sw1=int.Parse(s[14]),sw2=int.Parse(s[15]);if(P1&&sw1>lastSwing1)P1.ReplicateSwing();if(P2&&sw2>lastSwing2)P2.ReplicateSwing();lastSwing1=sw1;lastSwing2=sw2;
            SyncProjectiles(s[16]);SyncEffectEvents(s[17]);RoundActive=s[12]=="1";ended=s[13]=="1";
        }catch{}
    }
    void SyncProjectiles(string payload)
    {
        var seen=new HashSet<int>();if(!string.IsNullOrEmpty(payload))foreach(var row in payload.Split(';'))
        {
            var f=row.Split(',');if(f.Length!=6)continue;int id=int.Parse(f[0]),owner=int.Parse(f[1]);seen.Add(id);
            if(!replicatedProjectiles.TryGetValue(id,out var go)||!go){go=CreateProjectileObject(owner);var shot=go.GetComponent<ArenaProjectile>();shot.Init(Vector2.right,owner,false);shot.NetworkId=id;shot.ReplicatedOnly=true;replicatedProjectiles[id]=go;}
            go.transform.position=new Vector3(ArenaNetwork.Parse(f[2]),ArenaNetwork.Parse(f[3]),0);var projectile=go.GetComponent<ArenaProjectile>();projectile.Direction=new Vector2(ArenaNetwork.Parse(f[4]),ArenaNetwork.Parse(f[5]));
        }
        var stale=new List<int>();foreach(var pair in replicatedProjectiles)if(!seen.Contains(pair.Key)){if(pair.Value){var shot=pair.Value.GetComponent<ArenaProjectile>();if(shot)shot.EndTrail();Destroy(pair.Value);}stale.Add(pair.Key);}foreach(int id in stale)replicatedProjectiles.Remove(id);
    }
    GameObject CreateProjectileObject(int owner)
    {
        var prefab=owner==1?ProjectileMarkPrefab:ProjectileNativoPrefab;
        if(prefab!=null)return Instantiate(prefab);
        var g=new GameObject(owner==1?"Projectile_Mark":"Projectile_Nativo");var sr=g.AddComponent<SpriteRenderer>();sr.color=owner==1?Color.white:Color.black;g.AddComponent<CircleCollider2D>().isTrigger=true;g.AddComponent<ArenaProjectile>();return g;
    }
    public void SpawnProjectile(ArenaPlayerController from, Vector2 dir)
    {
        if (!IsAuthority) return;
        Vector3 origin = from.Muzzle != null ? from.Muzzle.position : from.transform.position + (Vector3)(dir * .75f);
        var g=CreateProjectileObject(from.PlayerIndex);g.transform.position=origin;g.GetComponent<ArenaProjectile>().Init(dir,from.PlayerIndex);
        if (!OfflineTestMode) EnqueueEffect("S",from.PlayerIndex,origin);
    }
    public void ProjectileWallImpact(ArenaProjectile projectile,Vector2 point)
    {
        if(!IsAuthority)return;
        int owner=projectile.Owner;var prefab=owner==1?ImpactMarkPrefab:ImpactNativoPrefab;
        SpawnParticleEffect(prefab,point,owner==1?Color.white:Color.black);
        var shooter=owner==1?P1:P2;if(shooter)ArenaPlayerController.PlaySoundAt(shooter.RicochetClip,point);
        EnqueueEffect("W",owner,point);
    }
    public void Damage(int player) { var p=player==1?P1:P2; if(p==null || p.Invulnerable)return; p.TakeDamage(); if(p.HP<=0){var prefab=player==1?DeathMarkPrefab:DeathNativoPrefab;SpawnParticleEffect(prefab,p.transform.position,player==1?Color.white:Color.black);if(player==2)p.PlaySound(p.DeathClip);EnqueueEffect("D",player,p.transform.position);p.Die();RoundWon(player==1?2:1);} }
    public void MeleeHit(int player, int targetPlayer)
    {
        if(!IsAuthority)return;
        if(player==targetPlayer)return;
        var target=targetPlayer==1?P1:P2;
        if(target)
        {
            int hpBefore=target.HP;
            Damage(target.PlayerIndex);
            if(target.HP<hpBefore)
            {
                var source=player==1?P1:P2;
                if(source)ArenaPlayerController.PlaySoundAt(source.ParryHitClip,target.transform.position);
                if(!OfflineTestMode)EnqueueEffect("M",player,target.transform.position);
            }
        }
    }
    public void QueueAudioEvent(string type,int owner,Vector3 position)
    {
        if(IsAuthority&&!OfflineTestMode)EnqueueEffect(type,owner,position);
    }
    void RoundWon(int winner)
    {
        RoundActive=false; if(winner==1)Score1++;else Score2++; roundPause=1.5f;
        if(Score1>=2 || Score2>=2) ended=true;
    }
    void EnqueueEffect(string type,int owner,Vector2 pos)
    {
        effectEventJournal.Enqueue(string.Join(",",++nextEffectEventId,type,owner,ArenaNetwork.F(pos.x),ArenaNetwork.F(pos.y)));
        while(effectEventJournal.Count>16)effectEventJournal.Dequeue();
    }
    void SyncEffectEvents(string payload)
    {
        if(string.IsNullOrEmpty(payload))return;
        foreach(var row in payload.Split(';'))
        {
            var f=row.Split(',');if(f.Length!=5)continue;
            try
            {
                int id=int.Parse(f[0]),owner=int.Parse(f[2]);if(id<=lastSeenEffectEventId)continue;lastSeenEffectEventId=id;
                var pos=new Vector2(ArenaNetwork.Parse(f[3]),ArenaNetwork.Parse(f[4]));
                var player=owner==1?P1:P2;
                if(f[1]=="W"){SpawnParticleEffect(owner==1?ImpactMarkPrefab:ImpactNativoPrefab,pos,owner==1?Color.white:Color.black);if(player)ArenaPlayerController.PlaySoundAt(player.RicochetClip,pos);}
                else if(f[1]=="D"){SpawnParticleEffect(owner==1?DeathMarkPrefab:DeathNativoPrefab,pos,owner==1?Color.white:Color.black);if(owner==2&&player)ArenaPlayerController.PlaySoundAt(player.DeathClip,pos);}
                else if(f[1]=="S"&&player)ArenaPlayerController.PlaySoundAt(player.ShotClip,pos);
                else if(f[1]=="O"&&player)ArenaPlayerController.PlaySoundAt(player.OverheatClip,pos);
                else if(f[1]=="A"&&player)ArenaPlayerController.PlaySoundAt(player.OverheatAttemptClip,pos);
                else if(f[1]=="M"&&player)ArenaPlayerController.PlaySoundAt(player.ParryHitClip,pos);
            }catch{}
        }
    }
    void SpawnParticleEffect(GameObject prefab,Vector2 pos,Color color)
    {
        if(prefab==null)return;var effect=Instantiate(prefab,pos,Quaternion.identity);
        var systems=effect.GetComponentsInChildren<ParticleSystem>();
        foreach(var ps in systems){var main=ps.main;main.startColor=color;if(!ps.isPlaying)ps.Play(true);}
        StartCoroutine(RetireParticleEffect(effect,systems));
    }
    System.Collections.IEnumerator RetireParticleEffect(GameObject effect,ParticleSystem[] systems)
    {
        yield return new WaitForEndOfFrame();
        foreach(var ps in systems)if(ps)ps.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        bool alive=true;
        while(alive)
        {
            alive=false;
            foreach(var ps in systems)if(ps&&ps.IsAlive(true)){alive=true;break;}
            if(alive)yield return null;
        }
        if(effect)Destroy(effect);
    }
    void ResetRound()
    {
        if(ended)return; latestClientInput=null; Round++; if(P1)P1.Respawn(p1SpawnPosition); if(P2){P2.SetMove(Vector2.zero);P2.Respawn(p2SpawnPosition);} RoundActive=true;
    }
    public static bool IsArenaWallCollider(Collider2D collider)
    {
        if (!collider) return false;
        for (Transform node=collider.transform; node!=null; node=node.parent)
        {
            string objectName=node.name;
            if (string.Equals(objectName,"paredes",System.StringComparison.OrdinalIgnoreCase) || objectName.StartsWith("Wall",System.StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
    public void Rematch() { if (!IsAuthority)return; Score1=Score2=0;Round=0;ended=false;roundPause=0;ResetRound(); }
    public void GoMenu() { ArenaNetwork.ShutdownAll(); SceneManager.LoadScene("MainMenu"); }
    void OnDestroy(){if(Instance==this)Instance=null;}
}
