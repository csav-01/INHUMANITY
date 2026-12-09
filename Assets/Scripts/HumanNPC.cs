using UnityEngine;
public class HumanNPC : MonoBehaviour
{
    public float health = 70;
    public bool dead;
    public Transform visual;
    public Vector3 Origin {get; private set;}
    Vector3 relay, roamGoal;
    float roamUntil;
    bool hasRoamGoal;
    float maxHealth;
    public Vector3 HealthBarAnchor => character ? character.HealthBarAnchor : transform.position + Vector3.up * 1.27f;
    public float HealthFraction => Mathf.Clamp01(health / Mathf.Max(1f, maxHealth));
    bool initialized, rocketEquipped;
    Vector3? respawnOrigin;
    public void SetRespawnOrigin(Vector3 identity) => respawnOrigin = identity;
    bool contesting;
    readonly HarborMovement movement = new HarborMovement();
    static readonly float[] FleeAngles = { 45, -45, 85, -85, 105, -105 };
    Vector3 fleeGoal;
    float nextFleeGoal;
    float nextHit, nextShot, flashUntil, aimReadyAt;
    Transform aimTarget;
    int rounds = 4;
    public enum Role { Dockworker, Medic, Scout, Guard }
    public Role profession;
    LineRenderer tracer;
    ZombieVisual character;
    public void Contest(Vector3 point)
    {
        relay = point;
        contesting = true;
        movement.Reset();
    }

    public void EndContest()
    {
        contesting = false;
        movement.Reset();
        nextFleeGoal = 0;
    }

    void Equip()
    {
        profession=(Role)VoxelCharacterArt.SurvivorRole(Origin);
        if (!visual) visual=transform.Find("Visual");
        if(visual && visual.TryGetComponent(out character))
        {
            int identity=VoxelCharacterArt.SurvivorSeed(Origin);
            character.BuildAppearance(identity,(int)profession,false);
        }
        if(profession==Role.Guard) health+=30;
        if(profession==Role.Scout) transform.localScale=new Vector3(.9f,1.03f,.9f);
        if(profession==Role.Dockworker) transform.localScale=new Vector3(1.09f,1,1.09f);
        EquipWeapon(InhumanityGame.Instance.LaunchersActive);
    }

    void EquipWeapon(bool rocket)
    {
        rocketEquipped = rocket;
        if (tracer) tracer.enabled = false;
        flashUntil = 0f;
        aimTarget = null;
        if (character) character.ClearGuardProp();
        if (!rocket && profession != Role.Guard) return;
        if (!rocket && !tracer)
        {
            tracer = gameObject.AddComponent<LineRenderer>();
            tracer.positionCount = 2;
            tracer.startWidth = .045f;
            tracer.endWidth = .012f;
            tracer.sharedMaterial = visual.GetComponentInChildren<Renderer>().sharedMaterial;
            tracer.enabled = false;
        }
        if (character) character.EquipGuardProp(tracer, rocket);
        rounds = 4;
        nextShot = Time.time + Random.Range(.4f, 1.3f);
    }

    Transform FindTarget(InhumanityGame game, Vector3 start, float range, bool needsSight)
    {
        float best = range * range;
        Transform target = null;
        void TryTarget(Transform candidate)
        {
            Vector3 delta = candidate.position - start;
            float distance = delta.sqrMagnitude;
            if (distance >= best) return;
            if (needsSight && Physics.Linecast(start, candidate.position, out var hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.collider.transform.IsChildOf(candidate)) return;
            best = distance;
            target = candidate;
        }
        TryTarget(game.player.transform);
        foreach (var follower in game.horde)
            if (follower && !follower.Fallen) TryTarget(follower.transform);
        return target;
    }

    static void DamageTarget(Transform target, float damage, string message)
    {
        if (target.TryGetComponent<PlayerZombie>(out var player)) player.Hurt(damage, message);
        else if (target.TryGetComponent<HordeFollower>(out var follower)) follower.Hurt(damage);
    }

    bool WeaponTick(InhumanityGame game)
    {
        Vector3 start = transform.position + Vector3.up * .5f;
        Transform target = game.SurvivorsAggressive ? FindTarget(game, start, rocketEquipped ? 20f : 15f, true) : null;
        if (character) character.AlertGuard(target);
        if (!target || Time.time < nextShot)
        {
            aimTarget = null;
            if (character) character.AimGuard(false);
            return false;
        }
        if (target != aimTarget)
        {
            aimTarget = target;
            aimReadyAt = Time.time + (rocketEquipped ? 1.15f : .42f);
            movement.Reset();
        }
        if (character) character.AimGuard(true);
        Vector3 direction = target.position - transform.position;
        direction.y = 0;
        if (direction.sqrMagnitude > .001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 720 * Time.deltaTime);
        if (Time.time < aimReadyAt) return true;
        if (rocketEquipped && !game.TryReserveRocket()) return true;

        aimTarget = null;
        if (character)
        {
            character.FireGuard();
            character.AimGuard(false);
            start = character.GuardMuzzle(start);
        }
        Vector3 end = target.position;
        if (rocketEquipped)
        {
            HarborRocket.Launch(start, end, transform);
            nextShot = Time.time + Random.Range(5.5f, 7f);
            return true;
        }

        float accuracy = Mathf.Lerp(.76f, .40f, Mathf.InverseLerp(2f, 15f, direction.magnitude));
        if (Random.value < accuracy) DamageTarget(target, game.Aggression == 2 ? 8f : 7f, "Hit by a guard's shot.");
        else end += (transform.right * (Random.value < .5f ? -1f : 1f) + Vector3.up * .25f) * Random.Range(1.1f, 2.4f);
        tracer.SetPosition(0, start);
        tracer.SetPosition(1, end);
        tracer.enabled = true;
        flashUntil = Time.time + .09f;
        rounds--;
        nextShot = Time.time + (rounds == 0 ? 3.5f : game.Aggression == 2 ? 1.05f : 1.65f);
        if (rounds == 0) rounds = 4;
        return true;
    }

    void Start() => InitializeSurvivor();

    public void InitializeSurvivor()
    {
        if (initialized) return;
        initialized = true;
        Origin = respawnOrigin ?? transform.position;
        Equip();
        maxHealth = health;
        InhumanityGame.Instance.humans.Add(this);
    }
    void Update()
    {
        if (dead) return;
        if (tracer) tracer.enabled = Time.time < flashUntil;
        var game = InhumanityGame.Instance;
        if (!game.started || game.player == null || game.player.health <= 0)
        {
            if (game.started && character)
            {
                aimTarget = null;
                character.AimGuard(false);
                character.AlertGuard(false);
            }
            return;
        }
        if (rocketEquipped != game.LaunchersActive) EquipWeapon(game.LaunchersActive);
        if ((rocketEquipped || profession == Role.Guard) && WeaponTick(game)) return;

        Transform meleeTarget = game.SurvivorsAggressive ? FindTarget(game, transform.position, 1.8f, true) : null;
        if (meleeTarget && Time.time >= nextHit)
        {
            DamageTarget(meleeTarget, 7f, "Hit by a survivor.");
            nextHit = Time.time + 1.5f;
            if (character) character.Punch();
        }
        if (contesting)
        {
            Vector3 direction = relay - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > 6.25f) Move(game.Routes, relay, 2.8f);
            else movement.Reset();
            return;
        }
        Transform nearby = FindTarget(game, transform.position, 9f, false);
        if (nearby)
        {
            Vector3 away = transform.position - nearby.position;
            away.y = 0;
            if (Time.time >= nextFleeGoal)
            {
                // Hold the escape target briefly so a detour can move sideways
                // without making the retreat target swing around the obstacle.
                Vector3 heading = away.sqrMagnitude > .01f ? away.normalized : transform.forward;
                fleeGoal = FindFleeGoal(game.Routes, heading);
                nextFleeGoal = Time.time + .8f;
            }
            Move(game.Routes, fleeGoal, profession == Role.Scout ? 3.2f : 2.5f);
        }
        else
        {
            nextFleeGoal = 0;
            Roam(game.Routes);
        }
    }

    void Roam(HarborRoutes routes)
    {
        Vector3 position = transform.position;
        Vector3 offset = roamGoal - position;
        offset.y = 0;
        if (Time.time >= roamUntil || (hasRoamGoal && offset.sqrMagnitude < .6f))
        {
            roamUntil = Time.time + .8f;
            hasRoamGoal = false;
            roamGoal = position;
            for (int i = 0; i < 12; i++)
            {
                Vector2 heading = Random.insideUnitCircle.normalized * Random.Range(3f, 10f);
                Vector3 candidate = position + new Vector3(heading.x, 0, heading.y);
                if (candidate.x < -88f || candidate.x > 85f || candidate.z < -70f || candidate.z > 77f) continue;
                if (!routes.Clear(position, candidate)) continue;
                if (!Physics.Raycast(candidate + Vector3.up * .25f, Vector3.down, out var ground, 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < .75f) continue;
                hasRoamGoal = true;
                roamGoal = candidate;
                roamUntil = Time.time + 9f;
                movement.Reset();
                break;
            }
        }
        Move(routes, roamGoal, 1.35f);
    }

    Vector3 FindFleeGoal(HarborRoutes routes, Vector3 heading)
    {
        Vector3 origin = transform.position;
        Vector3 straight = origin + heading * 5f;
        if (routes.CanStand(straight)) return straight;
        foreach (float angle in FleeAngles)
        {
            Vector3 candidate = origin + Quaternion.AngleAxis(angle, Vector3.up) * heading * 4f;
            if (routes.Clear(origin, candidate)) return candidate;
        }
        return straight;
    }

    void Move(HarborRoutes routes, Vector3 destination, float speed)
    {
        Vector3 steering = movement.Steering(routes, transform.position, destination, .55f);
        if (steering.sqrMagnitude < .0001f) return;
        transform.position += Vector3.ClampMagnitude(steering, speed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(steering), Time.deltaTime * 6f);
    }
    public void TakeDamage(float amount)
    {
        if (dead) return;
        health -= amount;
        if (health > 0)
        {
            if(visual && visual.TryGetComponent<ZombieVisual>(out var hit)) hit.Flinch();
            InhumanityGame.Instance.Notify("Human injured!");
            return;
        }
        var game = InhumanityGame.Instance;
        Transform humanModel = visual ? visual : transform.Find("Visual");
        if (!humanModel) { health = 1; return; }
        dead = true;
        if(tracer) Destroy(tracer);
        if(humanModel.TryGetComponent<ZombieVisual>(out var appearance)) appearance.Infect();
        game.humans.Remove(this);
        game.infected++;
        game.TotalInfections++;
        game.xp += 25;
        game.Notify("Human infected! +25 XP");
        gameObject.name = "Infected follower";
        if (!TryGetComponent<HordeFollower>(out var follower)) follower = gameObject.AddComponent<HordeFollower>();
        follower.origin = Origin;
        follower.profession = profession;
        enabled = false;
        Destroy(this);
    }
}
