using UnityEngine;

[RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody))]
public class HordeFollower : MonoBehaviour
{
    const float Speed = 3.4f;
    const float Reach = 1.7f;
    const float PlanarAcceleration = 22f;
    const float RegroupDistance = 1.25f;
    Rigidbody body;
    CapsuleCollider capsule;
    ZombieVisual visual;
    CharacterController playerController;
    public Vector3 origin;
    public HumanNPC.Role profession;
    float nextHit;
    const float MaxHealth = 55f;
    public float Health { get; private set; } = MaxHealth;
    public Vector3 HealthBarAnchor => visual ? visual.HealthBarAnchor : transform.position + Vector3.up * 1.27f;
    public float HealthFraction => Health / MaxHealth;
    public bool Fallen => Health <= 0;
    public void RestoreHealth(float amount) => Health = Mathf.Clamp(amount, 1f, MaxHealth);

    public void Hurt(float damage, Vector3 push = default)
    {
        if (Fallen) return;
        Health = Mathf.Max(0, Health - damage);
        if (Health > 0)
        {
            if (visual) visual.Flinch();
            body.AddForce(push, ForceMode.VelocityChange);
            return;
        }
        InhumanityGame.Instance.ReplaceFallenFollower(this);
        enabled = false;
        capsule.enabled = false;
        Destroy(gameObject);
    }
    float formationAngle;
    Vector3 post;
    Vector3 lastPursuitPosition;
    float pursuitDistance;
    float movementDeadline, approachDeadline, nextRecoveryAttempt;
    readonly HarborMovement movement = new HarborMovement();

    public void MarkPost()
    {
        post = body.position;
        movementDeadline = 0;
        movement.Reset();
    }

    void Awake()
    {
        capsule = GetComponent<CapsuleCollider>();
        capsule.radius = .47f;
        capsule.height = 2.08f;
        capsule.center = Vector3.zero;
        body = GetComponent<Rigidbody>();
        visual = GetComponentInChildren<ZombieVisual>(true);
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // Keep world contacts while excluding the horde from scene queries.
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    void Start()
    {
        var game = InhumanityGame.Instance;
        formationAngle = game.horde.Count * 137.508f * Mathf.Deg2Rad;
        MarkPost();
        game.horde.Add(this);
        PassThrough(game.player.GetComponent<CharacterController>());
    }

    public void PassThrough(CharacterController player)
    {
        playerController = player;
        if (player && capsule && player.enabled && capsule.enabled)
            Physics.IgnoreCollision(player, capsule, true);
    }

    void OnDisable()
    {
        if (visual) visual.SetPursuitSpeed(0f);
    }

    void OnDestroy()
    {
        if (InhumanityGame.Instance) InhumanityGame.Instance.horde.Remove(this);
    }

    void FixedUpdate()
    {
        var game = InhumanityGame.Instance;
        Vector3 motion = Vector3.zero;
        float pursuitSpeed = 0f;
        if (game && game.started && game.player && game.player.health > 0)
        {
            Vector3 playerPosition = game.player.transform.position;
            game.Routes.RecordPlayerPosition(playerPosition);

            var order = game.Order;
            bool holdsPost = order == InhumanityGame.HordeOrder.Stay || order == InhumanityGame.HordeOrder.Defend;
            HumanNPC target = null;
            switch (order)
            {
                case InhumanityGame.HordeOrder.Attack:
                    // The selected target comes from the shared order. Follower
                    // position, range and visibility do not change the target.
                    if (game.FocusTarget && !game.FocusTarget.dead) target = game.FocusTarget;
                    break;
                case InhumanityGame.HordeOrder.Swarm:
                case InhumanityGame.HordeOrder.Defend:
                    target = ClosestHuman(game, holdsPost ? post : body.position);
                    break;
            }

            bool focusedAttack = order == InhumanityGame.HordeOrder.Attack && target;
            game.Routes.RecordFocusPosition(focusedAttack ? target : null);
            Vector3 position = body.position;
            Vector3 scale = transform.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float routeRadius = radius + .007f;
            Vector3 playerOffset = playerPosition - position;
            playerOffset.y = 0;
            float playerDistance = playerOffset.magnitude;
            bool followingPlayer = !target && !holdsPost;
            Vector3 formation = new Vector3(Mathf.Sin(formationAngle), 0, Mathf.Cos(formationAngle)) * 2.1f;
            Vector3 slot = playerPosition + formation;
            bool playerVisible = followingPlayer && game.Routes.CanStrike(position, playerPosition);
            bool regrouping = followingPlayer && (playerDistance > 5f || !playerVisible ||
                !game.Routes.Clear(position, slot, routeRadius));
            Vector3 destination = target ? target.transform.position :
                holdsPost ? post : regrouping ? playerPosition : slot;

            Vector3 delta = destination - position;
            delta.y = 0;
            float distance = delta.magnitude;
            bool canReach = target && distance < Reach && game.Routes.CanStrike(position, destination);
            bool arrived = target ? canReach :
                regrouping ? playerVisible && playerDistance < RegroupDistance : distance < .3f;

            if (arrived)
            {
                movementDeadline = 0;
                movement.Reset();
            }
            else if (!RecoverPursuit(game.Routes, destination, distance, regrouping, focusedAttack, scale, radius))
            {
                float retryDelay = .35f + Mathf.Repeat(formationAngle, .33f);
                float arrivalDistance = target ? Reach - .1f : regrouping ? RegroupDistance - .1f : 0f;
                Vector3 steering = movement.Steering(game.Routes, position, destination,
                    retryDelay, regrouping, arrivalDistance, routeRadius, focusedAttack);
                bool pursuing = followingPlayer || focusedAttack;
                float speed = profession == HumanNPC.Role.Scout ? Speed * 1.35f : Speed;
                if (pursuing)
                {
                    float catchUp = Mathf.InverseLerp(3f, 12f, followingPlayer ? playerDistance : distance);
                    speed = Mathf.Lerp(speed, 8f * (1f + .08f * game.runner), catchUp);
                }
                if (pursuing && steering.sqrMagnitude <= .0001f)
                {
                    // Keep driving toward the goal while the planner retries.
                    // The Rigidbody still resolves contacts with the obstacle.
                    steering = focusedAttack ? delta : playerOffset;
                    motion = steering.normalized * speed;
                }
                else
                {
                    // Start slowing before arriving at a corner or formation slot.
                    float brakingSpeed = Mathf.Sqrt(2f * PlanarAcceleration * steering.magnitude);
                    motion = Vector3.ClampMagnitude(steering / Time.fixedDeltaTime, Mathf.Min(speed, brakingSpeed));
                }
                if (pursuing) pursuitSpeed = motion.magnitude;
                if (steering.sqrMagnitude > .0001f)
                    body.MoveRotation(Quaternion.RotateTowards(body.rotation,
                        Quaternion.LookRotation(steering), 320 * Time.fixedDeltaTime));
            }
            if (target && canReach && Time.time >= nextHit)
            {
                target.TakeDamage(profession==HumanNPC.Role.Dockworker ? 27 : 20);
                if(profession==HumanNPC.Role.Medic && game.player.health>0) game.player.health=Mathf.Min(100,game.player.health+2);
                nextHit = Time.time + 1f;
                if (visual) visual.Punch();
            }
        }
        if (visual) visual.SetPursuitSpeed(pursuitSpeed);
        Vector3 velocity = body.linearVelocity;
        Vector3 planar = Vector3.MoveTowards(new Vector3(velocity.x,0,velocity.z), motion, PlanarAcceleration * Time.fixedDeltaTime);
        body.linearVelocity = new Vector3(planar.x, velocity.y, planar.z);
    }

    bool RecoverPursuit(HarborRoutes routes, Vector3 destination, float distance, bool regrouping,
        bool focusedAttack, Vector3 scale, float radius)
    {
        if (!regrouping && !focusedAttack)
        {
            movementDeadline = 0;
            return false;
        }

        float now = Time.fixedTime;
        if (movementDeadline == 0)
        {
            lastPursuitPosition = body.position;
            pursuitDistance = distance;
            movementDeadline = now + 3f;
            approachDeadline = now + 8f;
            nextRecoveryAttempt = now;
        }

        Vector3 progress = body.position - lastPursuitPosition;
        progress.y = 0;
        if (progress.sqrMagnitude > .6f * .6f)
        {
            lastPursuitPosition = body.position;
            movementDeadline = now + 3f;
        }
        if (distance < pursuitDistance - .75f)
        {
            pursuitDistance = distance;
            approachDeadline = now + 8f;
        }

        // Also recover when the agent moves but never closes the gap, as
        // can happen when it repeatedly takes the same blocked approach.
        if ((now < movementDeadline && now < approachDeadline) || now < nextRecoveryAttempt) return false;
        nextRecoveryAttempt = now + .5f;

        float footHeight;
        if (focusedAttack)
        {
            if (!Physics.Raycast(destination, Vector3.down, out var targetGround, 1.75f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            footHeight = targetGround.point.y;
        }
        else
        {
            if (!playerController || !playerController.isGrounded) return false;
            footHeight = playerController.bounds.min.y;
        }

        // Leave room for the follower to run the last part of the approach.
        float recoveryRadius = focusedAttack ? Reach + .25f : 2.8f;
        float halfHeight = Mathf.Max(capsule.height * Mathf.Abs(scale.y) * .5f, radius);
        float capsuleSegment = halfHeight - radius;
        for (int ring = 0; ring < 2; ring++)
        {
            for (int i = 0; i < 12; i++)
            {
                float angle = formationAngle + i * Mathf.PI / 6f;
                Vector3 offset = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (recoveryRadius + ring * 1.5f);
                Vector3 probe = destination + offset;
                probe.y = footHeight + .35f;
                if (!Physics.Raycast(probe, Vector3.down, out var ground, .8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < .65f) continue;

                Vector3 landing = ground.point + Vector3.up * (halfHeight + .05f);
                Vector3 segment = Vector3.up * capsuleSegment;
                if (Physics.CheckCapsule(landing - segment, landing + segment, radius + .02f,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!routes.CanStrike(landing, destination)) continue;

                if (focusedAttack)
                {
                    // A clear line for a strike can be too narrow for the capsule.
                    Vector3 attackPoint = destination + offset.normalized * (Reach - .2f);
                    if (!routes.Clear(landing, attackPoint, radius + .007f)) continue;
                }

                body.position = landing;
                body.linearVelocity = Vector3.zero;
                // Reserve the point for the next follower's physics query.
                Physics.SyncTransforms();
                movementDeadline = 0;
                movement.Reset();
                return true;
            }
        }
        return false;
    }

    HumanNPC ClosestHuman(InhumanityGame game, Vector3 origin)
    {
        HumanNPC closest = null;
        float best = 49f;
        foreach (HumanNPC human in game.humans)
        {
            if (!human || human.dead) continue;
            float distance = (human.transform.position - origin).sqrMagnitude;
            if (distance >= best) continue;
            closest = human;
            best = distance;
        }
        return closest;
    }
}
