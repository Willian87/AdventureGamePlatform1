using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Owns the persistent player's combat, health and death/respawn lifecycle.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController), typeof(Collector), typeof(SpriteRenderer))]
public class PlayerCombat : MonoBehaviour
{
    public static PlayerCombat instance;
    public static event Action OnPlayerRespawn;
    public delegate void PlayerEvent();
    public static event PlayerEvent OnPlayerAttack;
    public event Action<int, int> HealthChanged;

    public enum LifeState { Alive, Dying, Respawning, GameOver }
    public LifeState State { get; private set; }
    public bool IsDead => State != LifeState.Alive;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    [Header("Health")]
    public PlayerHealthBar pHealthBar;
    [Min(1)] public int maxHealth = 100;
    public int currentHealth;
    [Min(0f)] [SerializeField] private float damageInvulnerabilityDuration = 0.35f;

    [Header("Combat")]
    [SerializeField] private Transform attackPoint;
    [Min(0.01f)] [SerializeField] private float attackPointRadius = 1f;
    [SerializeField] private LayerMask enemyLayerMask;
    [Min(1)] [SerializeField] private int enemyDamageValue = 20;
    [Min(0f)] [SerializeField] private float attackCooldown = 0.1f;
    [Min(0f)] [SerializeField] private float attackWindup = 0.125f;
    [Min(0.01f)] [SerializeField] private float attackDuration = 0.875f;
    [SerializeField] private KeyCode attackKey = KeyCode.E;
    [Tooltip("Prefer the clip event, with a fallback if an event is absent or interrupted.")]
    [SerializeField] private bool useAnimationEvents = true;
    [SerializeField] private AudioClip attackSound;

    [Header("Respawn")]
    [Range(0f, 1f)] [SerializeField] private float healthRestorePercentage = 0.3f;
    [Min(0f)] [SerializeField] private float deathDelay = 2f;
    [Min(0f)] [SerializeField] private float respawnControlDelay = 0.5f;
    [Min(0f)] [SerializeField] private float respawnInvulnerabilityDuration = 2f;
    [Min(0.01f)] [SerializeField] private float flashInterval = 0.1f;

    private static readonly int Attacking = Animator.StringToHash("isAttacking");
    private static readonly int Dead = Animator.StringToHash("isDead");
    private static readonly int Hurting = Animator.StringToHash("isHurting");
    private readonly HashSet<Component> damagedTargets = new HashSet<Component>();
    private Collider2D[] attackHits = new Collider2D[16];
    private Collider2D[] bodyColliders;
    private bool[] colliderDefaults;
    private Rigidbody2D rb;
    private Animator anim;
    private AudioSource audioSource;
    private SpriteRenderer sprite;
    private PlayerController movement;
    private Collector collector;
    private PlayerAttackState attack;
    private bool hasAttackEvent;
    private float attackFallbackAt;
    private Coroutine respawnRoutine;
    private GameController checkpointController;
    private Color normalColor;
    private float normalGravity;
    private float invulnerableUntil;
    private bool wasFlashing;
    private Vector3 fallbackSpawn;
    private string lastLevelName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        OnPlayerRespawn = null;
        OnPlayerAttack = null;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            enabled = false;
            Destroy(gameObject);
            return;
        }
        instance = this;
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        movement = GetComponent<PlayerController>();
        collector = GetComponent<Collector>();
        sprite = GetComponent<SpriteRenderer>();
        audioSource = GetComponentInChildren<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }
        bodyColliders = GetComponentsInChildren<Collider2D>(true);
        colliderDefaults = new bool[bodyColliders.Length];
        for (int i = 0; i < bodyColliders.Length; i++) colliderDefaults[i] = bodyColliders[i].enabled;
        if (anim.runtimeAnimatorController != null)
            foreach (AnimationClip clip in anim.runtimeAnimatorController.animationClips)
                foreach (AnimationEvent clipEvent in clip.events)
                    if (clipEvent.functionName == nameof(Attack)) hasAttackEvent = true;
        normalGravity = rb.gravityScale;
        normalColor = sprite.color;
        fallbackSpawn = transform.position;
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        State = LifeState.Alive;
        attack.Reset();
        if (attackPoint == null) attackPoint = transform.Find("RightPointMeleeAttack");
        if (attackPoint == null) Debug.LogError("Player combat requires an attack-point Transform.", this);
        DontDestroyOnLoad(gameObject);
        // Kept until destruction: this callback must reactivate a player hidden in the menu.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        PersistentGameplayUI.PreserveHUD();
        BindSceneReferences();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        UpdateInvulnerabilityVisual();
        if (State != LifeState.Alive) return;
        if (Input.GetKeyDown(attackKey)) TryAttack();
        // Animation events may consume the strike first; this is the timed fallback.
        if (attack.IsHitDue(Time.time) && (!useAnimationEvents || !hasAttackEvent || Time.time >= attackFallbackAt)) Attack();
        bool wasAttacking = attack.IsAttacking;
        attack.Advance(Time.time);
        if (wasAttacking && !attack.IsAttacking) anim.SetBool(Attacking, false);
    }

    public bool TryAttack()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || State != LifeState.Alive || attackPoint == null)
            return false;
        if (!attack.TryStart(Time.time, attackWindup, attackDuration, attackCooldown)) return false;
        attackFallbackAt = Time.time + Mathf.Max(attackDuration, attackWindup + 0.01f);
        anim.SetBool(Attacking, true);
        if (attackSound != null) audioSource.PlayOneShot(attackSound);
        OnPlayerAttack?.Invoke();
        return true;
    }

    // The existing Rogue Attack animation calls this method at its strike frame.
    public void Attack()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || State != LifeState.Alive ||
            attackPoint == null || !attack.TryConsumeHit(Time.time)) return;
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(enemyLayerMask);
        filter.useTriggers = true;
        int count;
        // Grow only when saturated, so a busy encounter never silently drops targets.
        while (true)
        {
            count = Physics2D.OverlapCircle(attackPoint.position, attackPointRadius, filter, attackHits);
            if (count < attackHits.Length) break;
            Array.Resize(ref attackHits, attackHits.Length * 2);
        }
        damagedTargets.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = attackHits[i];
            if (hit == null || hit.transform.IsChildOf(transform)) continue;
            Component receiver = FindDamageReceiver(hit);
            if (receiver == null || !damagedTargets.Add(receiver)) continue;
            if (receiver is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
            if (receiver is EnhancedBossBehavior enhanced) enhanced.TakeDamage(enemyDamageValue);
            else if (receiver is BossBehavior boss) boss.TakeDamage(enemyDamageValue);
            else if (receiver is EnemyDamage enemy) enemy.OnTakingDamage(enemyDamageValue);
            else if (receiver is BossDamage bossDamage) bossDamage.OnTakingDamage(enemyDamageValue);
            else if (receiver is BossDamage1 legacyBoss) legacyBoss.OnTakingDamage(enemyDamageValue);
        }
        Array.Clear(attackHits, 0, count);
    }

    private static Component FindDamageReceiver(Collider2D hit)
    {
        Behaviour receiver = hit.GetComponentInParent<EnhancedBossBehavior>();
        if (receiver != null && receiver.isActiveAndEnabled) return receiver;
        receiver = hit.GetComponentInParent<BossBehavior>();
        if (receiver != null && receiver.isActiveAndEnabled) return receiver;
        receiver = hit.GetComponentInParent<EnemyDamage>();
        if (receiver != null && receiver.isActiveAndEnabled) return receiver;
        receiver = hit.GetComponentInParent<BossDamage>();
        if (receiver != null && receiver.isActiveAndEnabled) return receiver;
        receiver = hit.GetComponentInParent<BossDamage1>();
        return receiver != null && receiver.isActiveAndEnabled ? receiver : null;
    }

    public void TakingDamage(int damage)
    {
        if (!isActiveAndEnabled || damage <= 0 || State != LifeState.Alive || IsInvulnerable || Time.timeScale <= 0f)
            return;
        CancelAttack();
        SetHealth(Mathf.Max(0, currentHealth - damage));
        if (currentHealth == 0) Die();
        else
        {
            invulnerableUntil = Time.time + damageInvulnerabilityDuration;
            anim.SetTrigger(Hurting);
        }
    }

    public void IncreaseHealth(int amount)
    {
        if (amount <= 0 || State != LifeState.Alive) return;
        SetHealth((int)Math.Min((long)maxHealth, (long)currentHealth + amount));
    }

    private void SetHealth(int health)
    {
        currentHealth = Mathf.Clamp(health, 0, maxHealth);
        if (pHealthBar != null) pHealthBar.SetHealth(currentHealth);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        State = LifeState.Dying;
        CancelAttack();
        invulnerableUntil = 0f;
        sprite.color = normalColor;
        movement.enabled = false;
        rb.velocity = Vector2.zero;
        rb.gravityScale = 0f;
        for (int i = 0; i < bodyColliders.Length; i++)
            if (bodyColliders[i] != null) bodyColliders[i].enabled = false;
        anim.SetBool(Dead, true);
        collector.DecreaseHeartCount();
        if (collector.GetHeartCount() > 0) respawnRoutine = StartCoroutine(Respawn());
        else State = LifeState.GameOver;
    }

    private IEnumerator Respawn()
    {
        yield return new WaitForSeconds(deathDelay);
        State = LifeState.Respawning;
        Vector3 position = checkpointController != null ?
            new Vector3(checkpointController.lastCheckPoint.x, checkpointController.lastCheckPoint.y, transform.position.z) : fallbackSpawn;
        RestoreBody(position);
        SetHealth(Mathf.Max(1, Mathf.RoundToInt(maxHealth * healthRestorePercentage)));
        invulnerableUntil = Time.time + respawnControlDelay + respawnInvulnerabilityDuration;
        OnPlayerRespawn?.Invoke();
        yield return new WaitForSeconds(respawnControlDelay);
        State = LifeState.Alive;
        movement.enabled = true;
        respawnRoutine = null;
    }

    private void UpdateInvulnerabilityVisual()
    {
        if (!IsInvulnerable)
        {
            if (wasFlashing) sprite.color = normalColor;
            wasFlashing = false;
            return;
        }
        wasFlashing = true;
        Color color = normalColor;
        if (Mathf.FloorToInt(Time.time / Mathf.Max(0.01f, flashInterval)) % 2 == 0) color.a *= 0.5f;
        sprite.color = color;
        if (Time.time + Time.deltaTime >= invulnerableUntil) sprite.color = normalColor;
    }

    private void CancelAttack()
    {
        attack.Reset();
        damagedTargets.Clear();
        if (anim != null) anim.SetBool(Attacking, false);
    }

    private void RestoreBody(Vector3 position)
    {
        movement.ResetMovementState();
        transform.position = position;
        rb.position = position;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.gravityScale = normalGravity;
        sprite.color = normalColor;
        for (int i = 0; i < bodyColliders.Length; i++)
            if (bodyColliders[i] != null) bodyColliders[i].enabled = colliderDefaults[i];
        anim.SetBool(Dead, false);
        anim.ResetTrigger(Hurting);
    }

    public void RestoreState(Vector3 position, int health)
    {
        if (respawnRoutine != null) StopCoroutine(respawnRoutine);
        respawnRoutine = null;
        CancelAttack();
        invulnerableUntil = 0f;
        State = LifeState.Alive;
        RestoreBody(position);
        movement.enabled = true;
        enabled = true;
        BindSceneReferences();
        SetHealth(Mathf.Clamp(health, 1, maxHealth));
        fallbackSpawn = position;
        if (checkpointController != null) checkpointController.lastCheckPoint = position;
    }

    private void BindSceneReferences()
    {
        checkpointController = GameController.instance;
        PlayerHealthBar sceneBar = PersistentGameplayUI.FindHUD<PlayerHealthBar>();
        if (sceneBar != null) pHealthBar = sceneBar;
        if (pHealthBar != null)
        {
            pHealthBar.SetMaxValue(maxHealth);
            pHealthBar.SetHealth(currentHealth);
        }
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode)
    {
        if (instance != this || mode != LoadSceneMode.Single) return;
        bool gameplay = scene.name.StartsWith("Level", StringComparison.Ordinal);
        gameObject.SetActive(gameplay);
        if (!gameplay)
        {
            lastLevelName = null;
            return;
        }
        bool freshLife = lastLevelName == null || lastLevelName == scene.name;
        RestoreState(transform.position, freshLife ? maxHealth : currentHealth);
        if (freshLife) collector.ResetLives();
        lastLevelName = scene.name;
    }

    private void OnDisable()
    {
        if (instance != this) return;
        if (respawnRoutine != null) StopCoroutine(respawnRoutine);
        respawnRoutine = null;
        CancelAttack();
        if (sprite != null) sprite.color = normalColor;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        enemyDamageValue = Mathf.Max(1, enemyDamageValue);
        attackPointRadius = Mathf.Max(0.01f, attackPointRadius);
        attackCooldown = Mathf.Max(0f, attackCooldown);
        attackWindup = Mathf.Max(0f, attackWindup);
        attackDuration = Mathf.Max(attackWindup + 0.01f, attackDuration);
        healthRestorePercentage = Mathf.Clamp01(healthRestorePercentage);
        deathDelay = Mathf.Max(0f, deathDelay);
        respawnControlDelay = Mathf.Max(0f, respawnControlDelay);
        respawnInvulnerabilityDuration = Mathf.Max(0f, respawnInvulnerabilityDuration);
        damageInvulnerabilityDuration = Mathf.Max(0f, damageInvulnerabilityDuration);
        flashInterval = Mathf.Max(0.01f, flashInterval);
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackPointRadius);
    }
}
