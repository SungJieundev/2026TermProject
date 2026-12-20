using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class EchoDefense : MonoBehaviour
{
    [Serializable]
    private sealed class Enemy
    {
        public Transform actor;
        public SpriteRenderer shell;
        [Min(0f)] public float arrival;
        [Min(0.1f)] public float speed = 2.4f;
        [NonSerialized] public Vector2 start;
        [NonSerialized] public Vector2 velocity;
        [NonSerialized] public float flight;
        [NonSerialized] public int streak;
        [NonSerialized] public bool pending;
    }

    [Serializable]
    private sealed class Impact
    {
        public Transform root;
        public SpriteRenderer ring;
        public SpriteRenderer[] sparks;
        [NonSerialized] public Color tint;
        [NonSerialized] public float life;
    }

    private static readonly Color Teal = new Color32(103, 249, 235, 255);
    private static readonly Color Gold = new Color32(255, 194, 99, 255);
    private static readonly Color Red = new Color32(255, 91, 107, 255);
    private static readonly Color IdleEnemy = new Color32(189, 71, 104, 255);

    [Header("Arena")]
    [SerializeField] private Camera arenaCamera;
    [SerializeField] private Transform hero;
    [SerializeField] private Transform heroFacing;
    [SerializeField] private Transform attackArc;
    [SerializeField] private SpriteRenderer arcSprite;
    [SerializeField] private SpriteRenderer reactor;
    [SerializeField] private Enemy[] enemies;
    [SerializeField] private Vector2 bounds = new Vector2(7.25f, 3.13f);

    [Header("Combat")]
    [SerializeField] private float moveSpeed = 5.8f;
    [SerializeField] private float launchSpeed = 15.5f;
    [SerializeField] private float hitReach = 2.2f;
    [SerializeField] private Impact[] impacts;
    [SerializeField] private AudioSource sound;
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip strikeSound;
    [SerializeField] private AudioClip crashSound;

    [Header("HUD")]
    [SerializeField] private Text healthLabel;
    [SerializeField] private Text threatsLabel;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Text comboLabel;
    [SerializeField] private Image damageFlash;
    [SerializeField] private RectTransform chargeBar;

    private const int ReactorHealth = 5;
    private const float AttackCooldown = 0.42f;
    private const float AttackStartup = 0.052f;
    private const float ThrowDuration = 0.72f;
    private const float EnemyCollisionDistance = 0.59f;

    private Vector3 cameraHome;
    private Vector2 heroStart;
    private float cameraSize;
    private Vector2 heroVelocity;
    private Vector2 attackDirection = Vector2.right;
    private Vector2 aimDirection = Vector2.right;
    private float worldTime;
    private float windup;
    private float cooldown;
    private float inputBuffer;
    private float freeze;
    private float arcLife;
    private float cameraShake;
    private float redFlash;
    private float comboLife;
    private int impactIndex;
    private int health;
    private int remaining;
    private int bestChain;
    private bool ended;
    private bool started;

    private void Awake()
    {
        heroStart = hero.position;
        cameraHome = arenaCamera.transform.position;
        cameraSize = arenaCamera.orthographicSize;
        foreach (Enemy enemy in enemies)
            enemy.start = enemy.actor.position;
        ResetRound();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
            ResetRound();

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.045f);
        if (!ended)
        {
            Vector2 move = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
            Vector3 mouse = Input.mousePosition;
            mouse.z = -arenaCamera.transform.position.z;
            Vector2 cursor = (Vector2)arenaCamera.ScreenToWorldPoint(mouse) - (Vector2)hero.position;
            if (cursor.sqrMagnitude > 0.05f)
                aimDirection = cursor.normalized;

            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
                inputBuffer = 0.17f;

            started |= move.sqrMagnitude > 0f || inputBuffer > 0f;
            if (freeze > 0f)
                freeze = Mathf.Max(0f, freeze - dt);
            else if (started)
                Simulate(move, dt);
        }

        AnimateFeedback(dt);
        UpdateHud();
    }

    private void Simulate(Vector2 move, float dt)
    {
        worldTime += dt;
        cooldown = Mathf.Max(0f, cooldown - dt);
        if (inputBuffer > 0f && cooldown <= 0f && windup <= 0f)
        {
            windup = AttackStartup;
            attackDirection = aimDirection;
            inputBuffer = 0f;
        }
        inputBuffer = Mathf.Max(0f, inputBuffer - dt);

        bool attacked = false;
        if (windup > 0f)
        {
            windup -= dt;
            if (windup <= 0f)
            {
                Strike();
                attacked = true;
            }
        }

        if (!attacked)
        {
            heroVelocity = Vector2.MoveTowards(heroVelocity, move * moveSpeed, 48f * dt);
            hero.position = Clamp((Vector2)hero.position + heroVelocity * dt, 0.1f);
        }
        Face(heroFacing, windup > 0f || arcLife > 0.08f ? attackDirection : aimDirection);

        if (freeze > 0f)
            return;

        // Small fixed-size travel steps keep a fast launched enemy from skipping a collision.
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.009f));
        for (int step = 0; step < steps && !ended && freeze <= 0f; step++)
            AdvanceEnemies(dt / steps);

        if (!ended && remaining == 0)
        {
            ended = true;
            statusLabel.text = $"방어 성공   |   최대 {bestChain}연쇄   |   R 다시 시작";
            Play(crashSound, 1.4f, 0.45f);
        }
    }

    private void Strike()
    {
        Vector2 start = hero.position;
        hero.position = Clamp(start + attackDirection * 0.62f, 0.1f);
        heroVelocity = attackDirection * (moveSpeed * 0.55f);
        cooldown = AttackCooldown;
        arcLife = 0.19f;
        attackArc.position = hero.position;
        Face(attackArc, attackDirection);

        Enemy target = null;
        float closest = float.MaxValue;
        foreach (Enemy enemy in enemies)
        {
            if (!IsWalking(enemy))
                continue;

            Vector2 delta = (Vector2)enemy.actor.position - start;
            float forward = Vector2.Dot(delta, attackDirection);
            float side = Mathf.Abs(delta.x * attackDirection.y - delta.y * attackDirection.x);
            if (forward >= -0.16f && forward <= hitReach &&
                side <= 0.48f + Mathf.Max(0f, forward) * 0.30f && delta.sqrMagnitude < closest)
            {
                closest = delta.sqrMagnitude;
                target = enemy;
            }
        }

        if (target == null)
        {
            Play(swingSound, 1f, 0.52f);
            return;
        }

        Launch(target, attackDirection, 1);
        Burst(target.actor.position, Gold, 0.058f, 0.18f);
        Play(strikeSound, 0.98f, 0.88f);
    }

    private void AdvanceEnemies(float dt)
    {
        foreach (Enemy enemy in enemies)
        {
            if (enemy.pending)
            {
                if (worldTime < enemy.arrival)
                    continue;
                enemy.pending = false;
                enemy.actor.gameObject.SetActive(true);
            }
            if (!enemy.actor.gameObject.activeSelf)
                continue;

            Vector2 position = enemy.actor.position;
            if (enemy.flight > 0f)
            {
                AdvanceThrow(enemy, position, dt);
                if (freeze > 0f)
                    return;
                continue;
            }

            Vector2 towardCore = (Vector2)reactor.transform.position - position;
            if (towardCore.sqrMagnitude < 0.83f * 0.83f)
            {
                Remove(enemy);
                health--;
                redFlash = 0.24f;
                Burst(position, Red, 0.028f, 0.17f);
                Play(crashSound, 0.7f, 0.62f);
                if (health <= 0)
                {
                    ended = true;
                    statusLabel.text = "발전기 파괴   |   R 다시 시작";
                    return;
                }
            }
            else
            {
                Vector2 direction = towardCore.normalized;
                enemy.actor.position = position + direction * (enemy.speed * dt);
                Face(enemy.actor, direction);
            }
        }
    }

    private void AdvanceThrow(Enemy enemy, Vector2 position, float dt)
    {
        Vector2 next = position + enemy.velocity * dt;
        if (Mathf.Abs(next.x) >= bounds.x || Mathf.Abs(next.y) >= bounds.y)
        {
            Remove(enemy);
            Burst(Clamp(next, 0f), Teal, 0.034f, 0.12f);
            Play(crashSound, 1.07f, 0.62f);
            return;
        }

        foreach (Enemy other in enemies)
        {
            if (other == enemy || !IsWalking(other))
                continue;

            Vector2 collisionOffset = (Vector2)other.actor.position - next;
            if (collisionOffset.sqrMagnitude > EnemyCollisionDistance * EnemyCollisionDistance)
                continue;

            Vector2 direction = enemy.velocity.normalized;
            if (Vector2.Dot(collisionOffset, direction) < -0.16f)
                continue;

            int chain = enemy.streak + 1;
            Remove(enemy);
            Launch(other, direction, chain);
            comboLife = 1.1f;
            comboLabel.text = chain + "연쇄";
            Burst(next, Teal, 0.045f, 0.18f);
            Play(crashSound, Mathf.Min(1.55f, 1.05f + chain * 0.12f), 0.88f);
            return;
        }

        enemy.actor.position = next;
        enemy.flight -= dt;
        if (enemy.flight <= 0f)
        {
            Remove(enemy);
            Burst(next, Teal, 0f, 0.06f);
        }
    }

    private void Launch(Enemy enemy, Vector2 direction, int chain)
    {
        enemy.velocity = direction * launchSpeed;
        enemy.flight = ThrowDuration;
        enemy.streak = chain;
        enemy.shell.color = chain == 1 ? Gold : Teal;
        bestChain = Mathf.Max(bestChain, chain);
        Face(enemy.actor, direction);
    }

    private static bool IsWalking(Enemy enemy)
    {
        return !enemy.pending && enemy.actor.gameObject.activeSelf && enemy.flight <= 0f;
    }

    private void Remove(Enemy enemy)
    {
        enemy.actor.gameObject.SetActive(false);
        remaining--;
    }

    private Vector2 Clamp(Vector2 point, float margin)
    {
        return new Vector2(
            Mathf.Clamp(point.x, -bounds.x + margin, bounds.x - margin),
            Mathf.Clamp(point.y, -bounds.y + margin, bounds.y - margin));
    }

    private static void Face(Transform target, Vector2 direction)
    {
        target.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private void Burst(Vector2 point, Color tint, float pause, float shake)
    {
        Impact impact = impacts[impactIndex];
        impactIndex = (impactIndex + 1) % impacts.Length;
        impact.root.position = point;
        impact.root.localRotation = Quaternion.Euler(0f, 0f, impactIndex * 27f);
        impact.tint = tint;
        impact.life = 0.30f;
        impact.root.gameObject.SetActive(true);
        freeze = Mathf.Max(freeze, pause);
        cameraShake = Mathf.Max(cameraShake, shake);
    }

    private void AnimateFeedback(float dt)
    {
        if (freeze <= 0f)
            arcLife = Mathf.Max(0f, arcLife - dt);
        Color arcTint = Gold;
        arcTint.a = arcLife / 0.19f;
        arcSprite.color = arcTint;
        attackArc.localScale = Vector3.one * (1f + (1f - arcTint.a) * 0.12f);

        arenaCamera.orthographicSize = Mathf.Max(cameraSize, 8.05f / arenaCamera.aspect);
        cameraShake = Mathf.MoveTowards(cameraShake, 0f, dt * 0.93f);
        float phase = Time.unscaledTime;
        arenaCamera.transform.position = cameraHome +
            new Vector3(Mathf.Sin(phase * 116f), Mathf.Cos(phase * 137f), 0f) * cameraShake;
        redFlash = Mathf.MoveTowards(redFlash, 0f, dt * 1.5f);
        damageFlash.color = new Color(Red.r, Red.g, Red.b, redFlash);
        reactor.color = Color.Lerp(Teal, Red, redFlash * 3.6f);

        comboLife = Mathf.Max(0f, comboLife - dt);
        comboLabel.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(comboLife * 3f));
        foreach (Impact impact in impacts)
        {
            if (impact.life <= 0f)
                continue;

            impact.life = Mathf.Max(0f, impact.life - dt);
            float fade = impact.life / 0.30f;
            impact.root.localScale = Vector3.one * Mathf.Lerp(0.46f, 1.58f, 1f - fade);
            Color tint = impact.tint;
            tint.a = fade * fade;
            impact.ring.color = tint;
            foreach (SpriteRenderer spark in impact.sparks)
                spark.color = tint;
            if (impact.life <= 0f)
                impact.root.gameObject.SetActive(false);
        }
    }

    private void Play(AudioClip clip, float pitch, float volume)
    {
        sound.pitch = pitch;
        sound.PlayOneShot(clip, volume);
    }

    private void UpdateHud()
    {
        healthLabel.text = $"발전기  {health}/{ReactorHealth}";
        healthLabel.color = health <= 2 ? Red : Teal;
        threatsLabel.text = $"남은 적  {remaining}";
        chargeBar.anchorMax = new Vector2(1f - cooldown / AttackCooldown, 1f);
    }

    private void ResetRound()
    {
        worldTime = windup = cooldown = inputBuffer = freeze = arcLife = cameraShake = redFlash = comboLife = 0f;
        remaining = enemies.Length;
        health = ReactorHealth;
        impactIndex = bestChain = 0;
        hero.position = heroStart;
        heroVelocity = Vector2.zero;
        aimDirection = attackDirection = Vector2.right;
        Face(heroFacing, aimDirection);
        ended = started = false;

        foreach (Enemy enemy in enemies)
        {
            enemy.actor.position = enemy.start;
            enemy.velocity = Vector2.zero;
            enemy.flight = 0f;
            enemy.pending = enemy.arrival > 0f;
            enemy.streak = 0;
            enemy.shell.color = IdleEnemy;
            Face(enemy.actor, (Vector2)reactor.transform.position - enemy.start);
            enemy.actor.gameObject.SetActive(!enemy.pending);
        }

        foreach (Impact impact in impacts)
        {
            impact.life = 0f;
            impact.root.gameObject.SetActive(false);
        }

        statusLabel.text = "WASD 이동   ·   마우스 조준   ·   클릭 / Space 강타   ·   R 재시작";
    }
}
