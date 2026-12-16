using UnityEngine;

public class ArenaProjectile : MonoBehaviour
{
    static int nextId;
    public int NetworkId;
    public Vector2 Direction;
    public float Speed = 20f;
    public int Owner;
    public bool Authoritative;
    public bool ReplicatedOnly;
    public SpriteRenderer Visual;
    public ParticleSystem Trail;
    float age;
    readonly RaycastHit2D[] collisionHits = new RaycastHit2D[16];
    readonly Collider2D[] overlapHits = new Collider2D[16];
    public void Init(Vector2 dir, int owner, bool authoritative = true)
    {
        Direction=dir.normalized;Owner=owner;Authoritative=authoritative;age=0;if(authoritative)NetworkId=++nextId;
        if(Visual==null)Visual=GetComponent<SpriteRenderer>();
        if(Visual!=null)Visual.color=Color.white;
        if(Trail==null)Trail=GetComponentInChildren<ParticleSystem>();
        if(Trail!=null){var main=Trail.main;main.startColor=owner==1?Color.white:Color.black;if(!Trail.isPlaying)Trail.Play(true);}
    }
    void Update()
    {
        if(ReplicatedOnly)return;
        Vector2 start = transform.position;
        float stepDistance = Speed * Time.deltaTime;
        transform.position += (Vector3)(Direction * stepDistance); age += Time.deltaTime;
        if (age > 1.5f) { EndTrail(); Destroy(gameObject); return; }
        if (!Authoritative) return;
        var filter = new ContactFilter2D();
        filter.SetLayerMask(~0);
        filter.useTriggers = true;
        Physics2D.SyncTransforms();
        int hitCount = Physics2D.CircleCast(start, .07f, Direction, filter, collisionHits, stepDistance + .01f);
        Collider2D impactCollider = null;
        Vector2 impactPoint = Vector2.zero;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            var hit = collisionHits[i];
            // CircleCastAll can report this projectile's own trigger collider.
            if (hit.collider == null || hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform)) continue;
            var player = hit.collider.GetComponentInParent<ArenaPlayerController>();
            // Triggers belonging to a player still count as a hit; other triggers are sensors/effects.
            if (hit.collider.isTrigger && player == null) continue;
            if (player != null && player.PlayerIndex == Owner) continue;
            if (player == null && !ArenaGameManager.IsArenaWallCollider(hit.collider)) continue;
            if (hit.distance < nearestDistance) { impactCollider = hit.collider; impactPoint = hit.point; nearestDistance = hit.distance; }
        }
        if (!impactCollider)
        {
            int overlapCount = Physics2D.OverlapCircle(transform.position, .07f, filter, overlapHits);
            for (int i = 0; i < overlapCount; i++)
            {
                var collider = overlapHits[i];
                if (!collider || collider.transform == transform || collider.transform.IsChildOf(transform)) continue;
                var player = collider.GetComponentInParent<ArenaPlayerController>();
                if (player != null && player.PlayerIndex == Owner) continue;
                if (player == null && (!ArenaGameManager.IsArenaWallCollider(collider) || collider.isTrigger)) continue;
                impactCollider = collider;
                impactPoint = collider.ClosestPoint(transform.position);
                break;
            }
            for (int i = 0; i < overlapCount; i++) overlapHits[i] = null;
        }
        if (impactCollider)
        {
            var player = impactCollider.GetComponentInParent<ArenaPlayerController>();
            if (player != null) ArenaGameManager.Instance?.Damage(player.PlayerIndex);
            else ArenaGameManager.Instance?.ProjectileWallImpact(this,impactPoint);
            EndTrail();
            Destroy(gameObject);
        }
    }
    public void EndTrail()
    {
        if(Trail==null)return;
        Trail.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        Trail.transform.SetParent(null,true);
        float life=Trail.main.startLifetime.constantMax;
        Destroy(Trail.gameObject,Mathf.Max(.1f,life));Trail=null;
    }
}
