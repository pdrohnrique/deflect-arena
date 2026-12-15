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
    float age;
    public void Init(Vector2 dir, int owner, bool authoritative = true) { Direction = dir.normalized; Owner = owner; Authoritative = authoritative; age = 0; if(authoritative)NetworkId=++nextId; }
    void Update()
    {
        if(ReplicatedOnly)return;
        transform.position += (Vector3)(Direction * Speed * Time.deltaTime); age += Time.deltaTime;
        if (age > 1.5f) { Destroy(gameObject); return; }
        if (!Authoritative) return;
        var hits = Physics2D.CircleCastAll(transform.position, .07f, Direction, Speed * Time.deltaTime, LayerMask.GetMask("Default"));
        foreach (var hit in hits)
        {
            var player = hit.collider.GetComponent<ArenaPlayerController>();
            if (player != null && player.PlayerIndex == Owner) continue;
            if (player != null && player.PlayerIndex != Owner) ArenaGameManager.Instance?.Damage(player.PlayerIndex);
            Destroy(gameObject);
            break;
        }
    }
}
