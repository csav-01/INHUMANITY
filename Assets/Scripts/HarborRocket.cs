using UnityEngine;

public sealed class HarborRocket : MonoBehaviour
{
    const float Speed = 11f;
    const float BlastRadius = 3.3f;
    Vector3 direction;
    float distanceLeft;
    Transform owner;
    bool exploding;
    float explosionAge;

    public static void Launch(Vector3 muzzle, Vector3 target, Transform shooter)
    {
        var projectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        projectile.name = "Harbor rocket";
        projectile.GetComponent<Collider>().enabled = false;
        projectile.transform.position = muzzle;
        projectile.transform.localScale = Vector3.one * .26f;
        var rocket = projectile.AddComponent<HarborRocket>();
        Vector3 offset = target - muzzle;
        rocket.direction = offset.normalized;
        rocket.distanceLeft = offset.magnitude;
        rocket.owner = shooter;
        rocket.Tint(new Color(1f, .51f, .15f));
    }

    void FixedUpdate()
    {
        if (exploding)
        {
            explosionAge += Time.fixedDeltaTime;
            transform.localScale = Vector3.one * Mathf.Lerp(.45f, BlastRadius * 2f, explosionAge / .28f);
            Tint(Color.Lerp(new Color(1f, .75f, .22f), new Color(.36f, .19f, .12f), explosionAge / .28f));
            if (explosionAge >= .28f) Destroy(gameObject);
            return;
        }

        Vector3 start = transform.position;
        float step = Mathf.Min(distanceLeft, Speed * Time.fixedDeltaTime);
        int mask = Physics.DefaultRaycastLayers | (1 << LayerMask.NameToLayer("Ignore Raycast"));
        float impactDistance = step;
        bool impact = false;
        foreach (var hit in Physics.SphereCastAll(start, .13f, direction, step, mask, QueryTriggerInteraction.Ignore))
        {
            if ((owner && hit.transform.IsChildOf(owner)) || hit.distance > impactDistance) continue;
            impactDistance = hit.distance;
            impact = true;
        }
        transform.position = start + direction * impactDistance;
        distanceLeft -= step;
        if (impact || distanceLeft <= 0f) Explode();
    }

    void Explode()
    {
        exploding = true;
        gameObject.name = "Harbor rocket explosion";
        var game = InhumanityGame.Instance;
        if (!game || !game.started || !game.player || game.player.health <= 0) return;
        Vector3 center = transform.position;
        float DamageAt(Transform target)
        {
            float distance = Vector3.Distance(center, target.position);
            if (distance > BlastRadius) return 0f;
            if (Physics.Linecast(center, target.position, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(target)) return 0f;
            return Mathf.Lerp(26f, 7f, distance / BlastRadius);
        }

        float playerDamage = DamageAt(game.player.transform);
        if (playerDamage > 0) game.player.Hurt(playerDamage, "Caught in a rocket blast.");
        for (int i = game.horde.Count - 1; i >= 0; i--)
        {
            var follower = game.horde[i];
            if (!follower || follower.Fallen) continue;
            float damage = DamageAt(follower.transform);
            if (damage <= 0) continue;
            Vector3 push = (follower.transform.position - center).normalized + Vector3.up * .45f;
            follower.Hurt(damage * 1.25f, push * 2.8f);
        }
    }

    void Tint(Color color)
    {
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", color);
        properties.SetColor("_BaseColor", color);
        GetComponent<Renderer>().SetPropertyBlock(properties);
    }
}
