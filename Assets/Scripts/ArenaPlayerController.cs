using UnityEngine;
using UnityEngine.InputSystem;

public class ArenaPlayerController : MonoBehaviour
{
    const float EnergyEpsilon = 0.0001f;
    public int PlayerIndex;
    public SpriteRenderer Body;
    public Transform AimPivot, Weapon, Muzzle;
    public SpriteRenderer WeaponRenderer;
    public Transform SabrePivot;
    public SpriteRenderer SabreRenderer;
    public Collider2D SabreCollider;
    public float SabreRotationAngle = 120f;
    public float Speed = 5f, ShotCost = .2f, Recharge = .4f, FireInterval = .15f, OverheatTime = 2f;
    public bool IsLocal;
    public InputActionAsset InputActions;
    InputActionAsset runtimeInputActions;
    public Vector2 AimDirection = Vector2.right;
    public float Energy = 1f; public int HP = 3;
    public int SwingSequence { get; private set; }
    InputActionMap playerMap; InputAction moveAction, fireAction, parryAction; float shotTimer, overheat, energyDelay, invulnerable, meleeCooldown;
    bool localInputBound;
    bool fireReleasedAfterOverheat = true;
    bool fire, melee, meleeHit; Vector2 move;
    Coroutine sabreAnimation;
    Quaternion sabreRestRotation;
    Quaternion weaponRestRotation;
    readonly Collider2D[] meleeHits = new Collider2D[8];
    readonly Collider2D[] movementOverlaps = new Collider2D[16];
    readonly RaycastHit2D[] movementHits = new RaycastHit2D[8];
    public bool FireIntent => fire;
    public bool MeleeIntent => melee;
    public Vector2 MoveIntent => move;
    public AudioClip ShotClip, HitClip, OverheatClip, OverheatAttemptClip;
    public AudioClip RicochetClip, ParryHitClip, DeathClip;
    public bool IsOverheated => overheat > 0;
    void Start()
    {
        EnsureAimRig();
        if (Weapon != null) weaponRestRotation = Weapon.localRotation;
        if (SabrePivot == null && AimPivot != null)
        {
            var sabre = new GameObject("Sabre"); SabrePivot = sabre.transform; SabrePivot.SetParent(AimPivot, false);
            SabrePivot.localPosition = new Vector3(.25f, 0, 0);
        }
        if (SabreRenderer == null && SabrePivot != null) SabreRenderer = SabrePivot.GetComponent<SpriteRenderer>();
        if (SabreCollider == null && SabrePivot != null) SabreCollider = SabrePivot.GetComponent<Collider2D>();
        if (SabrePivot != null) sabreRestRotation = SabrePivot.localRotation;
        if (SabreRenderer != null) SabreRenderer.enabled = false;
        if (SabreCollider != null) { SabreCollider.enabled = false; SabreCollider.gameObject.layer = 2; }
        if (IsLocal) EnableLocalInput();
    }
    public void SetLocalControl(bool active)
    {
        if(IsLocal==active&&(!active||localInputBound))return;
        if(localInputBound)DisableLocalInput();
        IsLocal=active;
        if(IsLocal)EnableLocalInput();
    }
    void EnableLocalInput()
    {
        if(localInputBound||InputActions==null)return;
        runtimeInputActions=Instantiate(InputActions);
        playerMap=runtimeInputActions.FindActionMap("Player",true);
        moveAction=playerMap.FindAction("Move",true);
        fireAction=playerMap.FindAction("Fire",true);
        parryAction=playerMap.FindAction("Parry",true);
        moveAction.performed+=OnMovePerformed;
        moveAction.canceled+=OnMoveCanceled;
        playerMap.Enable();
        localInputBound=true;
    }
    void DisableLocalInput()
    {
        if(!localInputBound)return;
        moveAction.performed-=OnMovePerformed;
        moveAction.canceled-=OnMoveCanceled;
        playerMap.Disable();
        playerMap=null;moveAction=null;fireAction=null;parryAction=null;
        if(runtimeInputActions!=null)Destroy(runtimeInputActions);
        runtimeInputActions=null;
        localInputBound=false;move=Vector2.zero;fire=false;melee=false;
    }
    void OnMovePerformed(InputAction.CallbackContext context)=>move=context.ReadValue<Vector2>();
    void OnMoveCanceled(InputAction.CallbackContext context)=>move=Vector2.zero;
    void Update()
    {
        if(IsLocal && fireAction != null){fire=fireAction.IsPressed();if(parryAction.WasPressedThisFrame())melee=true;else melee=false;}
        if (ArenaGameManager.Instance == null || !ArenaGameManager.Instance.RoundActive) return;
        var manager = ArenaGameManager.Instance;
        bool simulate = manager.IsAuthority || IsLocal;
        if (IsLocal)
        {
            var mouse = Mouse.current;
            if (mouse != null && Camera.main != null) { Vector3 p = Camera.main.ScreenToWorldPoint(mouse.position.ReadValue()); p.z = 0; AimDirection = ((Vector2)p - (Vector2)transform.position).normalized; }
        }
        shotTimer -= Time.deltaTime; meleeCooldown -= Time.deltaTime; invulnerable -= Time.deltaTime;
        UpdateAimRig();
        if (!simulate) return;
        MoveWithCollisions(move.normalized * Speed * Time.deltaTime);
        if (!fire && !fireReleasedAfterOverheat) fireReleasedAfterOverheat = true;
        if (overheat > 0) overheat = Mathf.Max(0, overheat - Time.deltaTime);
        if (energyDelay > 0) energyDelay -= Time.deltaTime;
        if (!fire && overheat <= 0 && fireReleasedAfterOverheat && energyDelay <= 0) Energy = Mathf.Min(1, Energy + Recharge * Time.deltaTime);
        if (fire && shotTimer <= 0)
        {
            if (overheat > 0 || Energy <= EnergyEpsilon)
            {
                shotTimer = FireInterval;
                if (manager.IsAuthority)
                {
                    Play(OverheatAttemptClip);
                    manager.QueueAudioEvent("A", PlayerIndex, transform.position);
                }
            }
            else if (Energy > EnergyEpsilon) Shoot();
        }
        if (melee && meleeCooldown <= 0) Swing();
    }
    public void MoveWithCollisions(Vector2 movement)
    {
        if (movement.sqrMagnitude <= 0) return;
        var bodyCollider = GetComponent<Collider2D>();
        if (bodyCollider == null) { transform.position += (Vector3)movement; return; }
        Physics2D.SyncTransforms();
        var filter = new ContactFilter2D();
        filter.SetLayerMask(~0);
        filter.useTriggers = false;
        Vector2 remaining = movement;
        for (int pass = 0; pass < 2 && remaining.sqrMagnitude > 0.000001f; pass++)
        {
            float radius = Mathf.Max(bodyCollider.bounds.extents.x, bodyCollider.bounds.extents.y) - 0.01f;
            int count = Physics2D.CircleCast(bodyCollider.bounds.center, radius, remaining.normalized, filter, movementHits, remaining.magnitude + 0.02f);
            float allowed = remaining.magnitude;
            Vector2 normal = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                var hit = movementHits[i];
                if (hit.collider == null || !ArenaGameManager.IsArenaWallCollider(hit.collider)) continue;
                if (hit.distance < allowed) { allowed = Mathf.Max(0, hit.distance - 0.01f); normal = hit.normal; }
            }
            Vector2 moved = remaining.normalized * allowed;
            Vector3 previousPosition = transform.position;
            transform.position += (Vector3)moved;
            Physics2D.SyncTransforms();
            int overlapCount = bodyCollider.Overlap(filter, movementOverlaps);
            bool overlapsWall = false;
            for (int i = 0; i < overlapCount; i++)
            {
                if (movementOverlaps[i] != null && ArenaGameManager.IsArenaWallCollider(movementOverlaps[i])) { overlapsWall = true; break; }
            }
            for (int i = 0; i < overlapCount; i++) movementOverlaps[i] = null;
            if (overlapsWall)
            {
                transform.position = previousPosition;
                Physics2D.SyncTransforms();
                remaining = Vector2.zero;
                break;
            }
            remaining -= moved;
            if (normal == Vector2.zero) break;
            remaining -= normal * Vector2.Dot(remaining, normal);
        }
    }
    void Shoot()
    {
        shotTimer = FireInterval; energyDelay = .35f;
        Energy = Energy <= ShotCost + EnergyEpsilon ? 0 : Energy - ShotCost;
        var manager = ArenaGameManager.Instance;
        if (manager == null || manager.IsAuthority) Play(ShotClip);
        ArenaGameManager.Instance.SpawnProjectile(this, AimDirection);
        if (Energy == 0)
        {
            overheat = OverheatTime; fireReleasedAfterOverheat = false;
            if (manager == null || manager.IsAuthority)
            {
                Play(OverheatClip);
                manager?.QueueAudioEvent("O", PlayerIndex, transform.position);
            }
        }
    }
    void Swing()
    {
        meleeCooldown = .6f; meleeHit=false; SwingSequence++; ShowSabre();
    }
    public void ReplicateSwing(){ShowSabre();}
    void ShowSabre()
    {
        if(WeaponRenderer!=null)WeaponRenderer.enabled=false;
        if(SabreRenderer!=null)SabreRenderer.enabled=true;
        if(SabreCollider!=null)SabreCollider.enabled=true;
        float flipSign=AimDirection.x<0?-1f:1f;
        Quaternion swingStart=sabreRestRotation*Quaternion.Euler(0,0,45f*flipSign);
        if(SabrePivot!=null)SabrePivot.localRotation=swingStart;
        if(sabreAnimation!=null)StopCoroutine(sabreAnimation);
        sabreAnimation=StartCoroutine(SpinSabre(swingStart,flipSign));
    }
    System.Collections.IEnumerator SpinSabre(Quaternion swingStart,float flipSign)
    {
        float elapsed=0, duration=.2f;
        Quaternion finishRotation=swingStart*Quaternion.Euler(0,0,SabreRotationAngle*flipSign);
        while(elapsed<duration)
        {
            elapsed+=Time.deltaTime;
            float progress=Mathf.Clamp01(elapsed/duration);
            if(SabrePivot!=null)SabrePivot.localRotation=Quaternion.Slerp(swingStart,finishRotation,progress);
            if(!meleeHit&&progress>=.5f)ResolveSabreHit();
            yield return null;
        }
        if(SabrePivot!=null)SabrePivot.localRotation=sabreRestRotation;
        if(SabreCollider!=null)SabreCollider.enabled=false;
        if(SabreRenderer!=null)SabreRenderer.enabled=false;
        if(WeaponRenderer!=null)WeaponRenderer.enabled=true;
        sabreAnimation=null;
    }
    void ResolveSabreHit()
    {
        meleeHit=true;
        var manager=ArenaGameManager.Instance;
        if(SabreCollider==null||manager==null||!manager.IsAuthority)return;
        Physics2D.SyncTransforms();
        var filter=new ContactFilter2D();
        filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
        filter.useTriggers=false;
    int count=SabreCollider.Overlap(filter,meleeHits);
        for(int i=0;i<count;i++)
        {
            var target=meleeHits[i]?meleeHits[i].GetComponentInParent<ArenaPlayerController>():null;
            if(target!=null&&target!=this){manager.MeleeHit(PlayerIndex,target.PlayerIndex);break;}
        }
        for(int i=0;i<count;i++)meleeHits[i]=null;
    }
    public bool Invulnerable => invulnerable > 0;
    public void TakeDamage()
    {
        if (Invulnerable) return; HP--; invulnerable = .5f; Play(HitClip); StartCoroutine(DamageFlash());
    }
    public void ReplicateDamage(int hp)
    {
        bool wasAlive=HP>0;
        if(hp<HP){invulnerable=.5f;Play(HitClip);if(hp>0)StartCoroutine(DamageFlash());}
        else if(hp>HP&&hp>0)RestoreVisuals();
        HP=hp;
        if(HP<=0&&wasAlive)Die();
    }
    public void Die()
    {
        StopAllCoroutines(); sabreAnimation=null;
        foreach(var renderer in GetComponentsInChildren<SpriteRenderer>(true))renderer.enabled=false;
        if(SabreCollider!=null)SabreCollider.enabled=false;
        var bodyCollider=GetComponent<Collider2D>();if(bodyCollider!=null)bodyCollider.enabled=false;
    }
    public void Respawn(Vector3 position)
    {
        transform.position=position;HP=3;Energy=1;overheat=0;fireReleasedAfterOverheat=true;energyDelay=0;invulnerable=0;shotTimer=0;meleeCooldown=0;fire=false;melee=false;
        if(SabrePivot!=null)SabrePivot.localRotation=sabreRestRotation;
        RestoreVisuals();
    }
    void RestoreVisuals()
    {
        foreach(var renderer in GetComponentsInChildren<SpriteRenderer>(true))renderer.enabled=true;
        if(SabreRenderer!=null)SabreRenderer.enabled=false;
        if(SabreCollider!=null)SabreCollider.enabled=false;
        var bodyCollider=GetComponent<Collider2D>();if(bodyCollider!=null)bodyCollider.enabled=true;
        if(Body!=null)Body.color=Color.white;
        if(WeaponRenderer!=null)WeaponRenderer.enabled=true;
    }
    System.Collections.IEnumerator DamageFlash()
    {
        if (Body == null) yield break; var c = Body.color;
        for (int i=0;i<5;i++) { Body.color = i%2==0 ? Color.white : new Color(.55f,.55f,.55f,1); yield return new WaitForSeconds(.07f); }
        Body.color = c;
    }
    public void SetMove(Vector2 v) => move = v;
    public void SetRemoteAim(float angle) => AimDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    public void RemoteFire(bool held)
    {
        fire = held;
        if (held && shotTimer <= 0 && Energy > EnergyEpsilon && overheat <= 0) Shoot();
    }
    public void RemoteMelee() { if (meleeCooldown <= 0) Swing(); }
    public void PlaySound(AudioClip clip) { Play(clip); }
    public static void PlaySoundAt(AudioClip clip, Vector3 position)
    {
        if (clip == null) return;
        var soundObject = new GameObject("SFX_" + clip.name);
        var source = soundObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = 1f;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.playOnAwake = false;
        source.Play();
        Destroy(soundObject, Mathf.Max(.1f, clip.length));
    }
    void Play(AudioClip clip) { PlaySoundAt(clip, transform.position); }
    void EnsureAimRig()
    {
        if (Weapon == null) return;
        if (AimPivot == null)
        {
            var oldParent = Weapon.parent;
            var pivotObject = new GameObject("AimPivot");
            AimPivot = pivotObject.transform;
            AimPivot.SetParent(oldParent, false);
            AimPivot.localPosition = Weapon.localPosition;
            AimPivot.localRotation = Quaternion.identity;
            Weapon.SetParent(AimPivot, false);
            Weapon.localPosition = Vector3.zero;
            Weapon.localRotation = Quaternion.identity;
        }
        if (WeaponRenderer == null) WeaponRenderer = Weapon.GetComponent<SpriteRenderer>();
        if (Muzzle == null)
        {
            var muzzleObject = new GameObject("Muzzle");
            Muzzle = muzzleObject.transform;
            Muzzle.SetParent(Weapon, false);
            Muzzle.localPosition = new Vector3(.6f, 0, 0);
        }
    }
    void UpdateAimRig()
    {
        if (AimPivot == null || Weapon == null) return;
        bool left = AimDirection.x < 0;
        AimPivot.right = AimDirection;
        Weapon.localRotation = weaponRestRotation;
        if (Body != null) Body.flipX = left;
        if (WeaponRenderer != null) { WeaponRenderer.flipX = false; WeaponRenderer.flipY = left; }
        // Mirror the complete sabre rig so the collider mirrors with the sprite.
        if (SabrePivot != null) SabrePivot.localScale = new Vector3(1, left ? -1 : 1, 1);
        if (SabreRenderer != null) { SabreRenderer.flipX = false; SabreRenderer.flipY = false; }
    }
    void OnDestroy() { DisableLocalInput(); }
}
