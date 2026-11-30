using UnityEngine;

// Bala do fuzil de precisao: voa a 380 m/s, cai com a gravidade e deixa um rastro curto.
public class Bullet : MonoBehaviour
{
    public Actor owner;
    public Vector3 vel;
    public WeaponDef def;
    public float mult = 1f;
    public Vector3 visualOffset;
    public Transform muzzleRef;
    float age;
    bool flybyPlayed;
    int trailId = -1;
    static readonly RaycastHit[] hitBuf = new RaycastHit[12];

    void Start()
    {
        Vector3 visStart = (muzzleRef != null && muzzleRef.gameObject.activeInHierarchy) ? muzzleRef.position : transform.position + visualOffset;
        trailId = Fx.BeginSniperTrail(visStart);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        vel += Vector3.down * 9.81f * dt;
        Vector3 step = vel * dt;
        float dist = step.magnitude;
        if (dist < 0.0001f) return;
        Vector3 dir = step / dist;
        Vector3 from = transform.position;
        if (age < 0.025f && muzzleRef != null && muzzleRef.gameObject.activeInHierarchy)
            visualOffset = muzzleRef.position - from;
        Vector3 visFrom = from + visualOffset;
        visualOffset *= Mathf.Exp(-45f * dt);

        int n = Physics.RaycastNonAlloc(from, dir, hitBuf, dist, ~0, QueryTriggerInteraction.Ignore);
        int best = -1;
        for (int i = 0; i < n; i++)
        {
            if (owner != null && Combat.ActorOf(hitBuf[i].collider) == owner) continue;
            if (best < 0 || hitBuf[i].distance < hitBuf[best].distance) best = i;
        }
        if (best >= 0)
        {
            bool head, killed;
            float d = Combat.ApplyDropoff(def, hitBuf[best].distance, def.damage * mult);
            Actor hitActor = Combat.ActorOf(hitBuf[best].collider);
            bool hitLocal = Game.I != null && hitActor != null && hitActor == Game.I.player;
            if (!flybyPlayed) flybyPlayed = Combat.TryBulletFlyby(owner, from, hitBuf[best].point, hitLocal);
            bool hit = Combat.BulletHit(owner, hitBuf[best], dir, d, def.headMult, def.chestMult, def.name, def.color, out head, out killed);
            Fx.EndSniperTrail(trailId, hitBuf[best].point);
            Fx.Tracer(visFrom, hitBuf[best].point, new Color(1f, 0.9f, 0.7f, 0.55f), 0.011f, 0.06f, muzzleRef);
            if (hit && owner != null && owner.isPlayer && Game.I != null) Game.I.Hitmarker(head, killed);
            Destroy(gameObject);
            return;
        }
        Vector3 nextPos = from + step;
        Vector3 visTo = nextPos + visualOffset;
        if (!flybyPlayed) flybyPlayed = Combat.TryBulletFlyby(owner, from, nextPos, false);
        transform.position = nextPos;
        Fx.StepSniperTrail(trailId, visTo);
        Fx.Tracer(visFrom, visTo, new Color(1f, 0.9f, 0.7f, 0.45f), 0.009f, 0.05f, muzzleRef);
        if (age > 3f || transform.position.y < -30f)
        {
            Fx.EndSniperTrail(trailId, visTo);
            Destroy(gameObject);
        }
    }
}
