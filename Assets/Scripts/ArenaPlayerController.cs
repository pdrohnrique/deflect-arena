using UnityEngine;
using UnityEngine.InputSystem;

public class ArenaPlayerController : MonoBehaviour
{
    public int PlayerIndex;
    public SpriteRenderer Body;
    public Transform Weapon;
    public float Speed = 5f, ShotCost = .2f, Recharge = .4f, FireInterval = .15f, OverheatTime = 2f;
    public bool IsLocal;
    public InputActionAsset InputActions;
    public Vector2 AimDirection = Vector2.right;
    public float Energy = 1f; public int HP = 3;
    public int SwingSequence { get; private set; }
    InputActionMap playerMap; InputAction fireAction, parryAction; float shotTimer, overheat, energyDelay, invulnerable, meleeCooldown, meleeActive;
    bool fire, melee, meleeHit; Vector2 move;
    public bool FireIntent => fire;
    public bool MeleeIntent => melee;
    public AudioClip ShotClip, HitClip, SabreClip, OverheatClip;
    public bool IsOverheated => overheat > 0;
    void Start()
    {
        if (IsLocal && InputActions != null)
        {
            var map = InputActions.FindActionMap("Player", true); map.Enable();
            var aMove = map.FindAction("Move", true); fireAction = map.FindAction("Fire", true); parryAction = map.FindAction("Parry", true);
            aMove.performed += c => move = c.ReadValue<Vector2>(); aMove.canceled += _ => move = Vector2.zero;
            playerMap = map;
        }
    }
    void Update()
    {
        if(IsLocal && fireAction != null){fire=fireAction.IsPressed();if(parryAction.WasPressedThisFrame())melee=true;else melee=false;}
        if (ArenaGameManager.Instance == null || !ArenaGameManager.Instance.RoundActive) return;
        bool simulate = ArenaSession.IsHost || IsLocal;
        if (!simulate) return;
        if (IsLocal)
        {
            var mouse = Mouse.current;
            if (mouse != null && Camera.main != null) { Vector3 p = Camera.main.ScreenToWorldPoint(mouse.position.ReadValue()); p.z = 0; AimDirection = ((Vector2)p - (Vector2)transform.position).normalized; }
        }
        transform.position += (Vector3)(move.normalized * Speed * Time.deltaTime);
        var b = ArenaGameManager.Instance.Bounds;
        transform.position = new Vector3(Mathf.Clamp(transform.position.x, b.xMin + .4f, b.xMax - .4f), Mathf.Clamp(transform.position.y, b.yMin + .4f, b.yMax - .4f), 0);
        if (Weapon != null) Weapon.right = AimDirection;
        shotTimer -= Time.deltaTime; meleeCooldown -= Time.deltaTime; meleeActive -= Time.deltaTime; invulnerable -= Time.deltaTime;
        if (overheat > 0) overheat -= Time.deltaTime;
        if (energyDelay > 0) energyDelay -= Time.deltaTime;
        if (!fire && overheat <= 0 && energyDelay <= 0) Energy = Mathf.Min(1, Energy + Recharge * Time.deltaTime);
        if (fire && shotTimer <= 0 && Energy >= ShotCost && overheat <= 0) Shoot();
        if (melee && meleeCooldown <= 0) Swing();
        if (meleeActive > 0 && !meleeHit) { ArenaGameManager.Instance.MeleeHit(PlayerIndex, (Vector2)transform.position + AimDirection * .65f); meleeHit=true; }
    }
    void Shoot()
    {
        shotTimer = FireInterval; energyDelay = .35f; Energy = Mathf.Max(0, Energy - ShotCost); Play(ShotClip);
        ArenaGameManager.Instance.SpawnProjectile(this, AimDirection);
        if (Energy <= 0) { overheat = OverheatTime; Play(OverheatClip); }
    }
    void Swing()
    {
        meleeCooldown = .6f; meleeActive = .2f; meleeHit=false; SwingSequence++; Play(SabreClip); ShowSwingVisual();
    }
    public void ReplicateSwing(){Play(SabreClip);ShowSwingVisual();}
    void ShowSwingVisual(){if(Weapon!=null)StartCoroutine(SabreFlash());}
    System.Collections.IEnumerator SabreFlash()
    {
        var sr=Weapon.GetComponent<SpriteRenderer>();var old=Weapon.localScale;var color=sr?sr.color:Color.white;
        Weapon.localScale=new Vector3(old.x*1.8f,old.y*2.8f,old.z);if(sr)sr.color=Color.white;
        yield return new WaitForSeconds(.2f);Weapon.localScale=old;if(sr)sr.color=color;
    }
    public bool Invulnerable => invulnerable > 0;
    public void TakeDamage()
    {
        if (Invulnerable) return; HP--; invulnerable = .5f; Play(HitClip); StartCoroutine(DamageFlash());
    }
    public void ReplicateDamage(int hp){HP=hp;invulnerable=.5f;Play(HitClip);StartCoroutine(DamageFlash());}
    System.Collections.IEnumerator DamageFlash()
    {
        if (Body == null) yield break; var c = Body.color;
        for (int i=0;i<5;i++) { Body.color = i%2==0 ? Color.white : new Color(.55f,.55f,.55f,1); yield return new WaitForSeconds(.07f); }
        Body.color = c;
    }
    public void SetMove(Vector2 v) => move = v;
    public void SetRemoteAim(float angle) => AimDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    public void RemoteFire() { if (shotTimer <= 0 && Energy >= ShotCost && overheat <= 0) Shoot(); }
    public void RemoteMelee() { if (meleeCooldown <= 0) Swing(); }
    void Play(AudioClip clip) { if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, .7f); }
    void OnDestroy() { if (playerMap != null) playerMap.Disable(); }
}
