using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerZombie : MonoBehaviour
{
    static readonly Vector3 StreetSpawn = new Vector3(3f, 1.15f, 8f);
    const float RecoveryDelay = 3f;
    const float RecoveryProtection = 2f;
    const float SafePositionDelay = 4f;
    const float OutOfBoundsHeight = -3f;
    public float stamina = 100;
    float lastDamage, recoverAt;
    bool exhausted;
    public float health = 100;
    public float distanceWalked;
    public bool hasSprinted, hasAttacked;
    CharacterController controller;
    Transform visual;
    float verticalSpeed, nextAttack, respawnAt;
    Vector3 lastPosition;
    Vector3 recoveryPosition;
    float protectedUntil;
    public string DefeatedBy { get; private set; }
    void Start()
    {
        controller = GetComponent<CharacterController>();
        visual = transform.Find("Visual");
        recoveryPosition = StreetSpawn;
        Warp(StreetSpawn);
    }
    public void Warp(Vector3 point)
    {
        controller.enabled = false;
        transform.position = point;
        controller.enabled = true;
        foreach (var follower in InhumanityGame.Instance.horde)
            if (follower) follower.PassThrough(controller);
        verticalSpeed = 0;
        lastPosition = transform.position;
    }
    public void RestoreCheckpoint(Vector3 position, float savedHealth, float savedStamina)
    {
        Warp(position);
        recoveryPosition = position;
        health = savedHealth;
        stamina = savedStamina;
        protectedUntil = Time.time + RecoveryProtection;
    }

    void SpendStamina(float amount)
    {
        stamina = Mathf.Max(0, stamina-amount);
        recoverAt = Time.time+.65f;
        if (stamina <= 0) exhausted = true;
    }

    void Update()
    {
        var game = InhumanityGame.Instance;
        if (game == null || !game.started) return;
        if (health <= 0)
        {
            if (Time.time >= respawnAt)
            {
                game.RestartAfterDeath();
            }
            return;
        }
        if (transform.position.y < OutOfBoundsHeight)
        {
            Warp(recoveryPosition);
            protectedUntil = Time.time + RecoveryProtection;
            game.Notify("Returned to safe ground.");
            return;
        }
        Vector3 forward = Camera.main.transform.forward; forward.y = 0; forward.Normalize();
        Vector3 right = Camera.main.transform.right; right.y = 0; right.Normalize();
        Vector3 input = forward * (game.Axis(12,13)) + right * (game.Axis(15,14));
        input = Vector3.ClampMagnitude(input, 1);
        bool sprint = game.Held(5) && input.sqrMagnitude > 0.01f;
        if (stamina <= 0) exhausted = true;
        if (stamina >= 25) exhausted = false;
        sprint &= !exhausted;
        if (sprint) SpendStamina(14*Time.deltaTime);
        else if (Time.time >= recoverAt) stamina = Mathf.Min(100, stamina+16*Time.deltaTime);
        if (game.regrowth > 0 && Time.time-lastDamage > 8) health=Mathf.Min(100,health+game.regrowth*Time.deltaTime);
        if (sprint) hasSprinted = true;
        if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -1.5f;
        if (controller.isGrounded && game.Pressed(6)) verticalSpeed = 6f;
        verticalSpeed -= 18f * Time.deltaTime;
        controller.Move((input * (exhausted ? 2.15f : sprint ? 7.5f : 4.5f) * (1+.08f*game.runner) + Vector3.up * verticalSpeed) * Time.deltaTime);
        if (controller.isGrounded && Time.time >= lastDamage + SafePositionDelay &&
            Time.time >= protectedUntil)
            recoveryPosition = transform.position;
        distanceWalked += Vector3.Distance(lastPosition, transform.position); lastPosition = transform.position;
        if (input.sqrMagnitude > 0.05f) visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(input), Time.deltaTime * 12);
        bool infect = game.Pressed(InhumanityGame.InfectAction);
        if ((game.Pressed(InhumanityGame.MeleeAction) || infect) && stamina >= 15 && Time.time >= nextAttack)
        {
            SpendStamina(15);
            nextAttack = Time.time + 0.65f; hasAttacked = true;
            var hit = visual.GetComponent<ZombieVisual>(); if (hit != null) hit.Punch();
            HumanNPC closest = null; float best = 2.6f;
            foreach (var human in game.humans)
            {
                if (human == null || human.dead) continue;
                Vector3 delta = human.transform.position - transform.position; delta.y = 0;
                if (delta.magnitude < best && Vector3.Dot(visual.forward, delta.normalized) > 0.1f) { closest = human; best = delta.magnitude; }
            }
            if (closest != null) closest.TakeDamage(infect && closest.health <= 40 ? 100 : 35+7*game.claws);
        }
    }
    public void Hurt(float amount, string source)
    {
        if (health <= 0 || Time.time < protectedUntil) return;
        lastDamage = Time.time;
        health = Mathf.Max(0, health - amount * InhumanityGame.Instance.difficulty);
        if (health > 0)
        {
            InhumanityGame.Instance.Notify(source);
            return;
        }
        DefeatedBy = source;
        respawnAt = Time.time + RecoveryDelay;
    }
}
