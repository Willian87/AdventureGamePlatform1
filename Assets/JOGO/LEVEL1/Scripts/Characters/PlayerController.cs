using UnityEngine;

/// <summary>Reads input per frame and applies player motion only in physics steps.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(Collider2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [Min(0.01f)] [SerializeField] private float groundCheckRadius = 0.07f;
    [Min(0f)] [SerializeField] private float speed = 3f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask groundLayerMask;
    [Min(0f)] [SerializeField] private float jumpForce = 4f;
    [Min(0f)] [SerializeField] private float jumpTime = 0.3f;
    [Min(0f)] [SerializeField] private float coyoteTime = 0.1f;
    [Min(0f)] [SerializeField] private float jumpBufferTime = 0.12f;
    [Range(0f, 1f)] [SerializeField] private float jumpReleaseMultiplier = 0.5f;

    [Header("Climbing")]
    [SerializeField] private Transform ladderCheck;
    [SerializeField] private LayerMask ropeLayerMask;
    [Min(0f)] [SerializeField] private float climbSpeed = 1f;
    [Min(0.01f)] [SerializeField] private float ladderCheckDistance = 1f;

    [Header("Runtime state")]
    [SerializeField] private bool isGrounded;
    [SerializeField] private bool isClimbing;
    public bool IsGrounded => isGrounded;
    public bool IsClimbing => isClimbing;
    public bool IsFacingRight => isFacingRight;

    private static readonly int Walking = Animator.StringToHash("isWalking");
    private static readonly int Grounded = Animator.StringToHash("isGrounded");
    private static readonly int Climbing = Animator.StringToHash("isClimbing");
    private static readonly int Jumping = Animator.StringToHash("isJumping");
    private static readonly int WalkingJumping = Animator.StringToHash("isWalkingJumping");
    private static readonly int Jump = Animator.StringToHash("Jump");
    private static readonly int WalkingJump = Animator.StringToHash("WalkingJump");

    private readonly Collider2D[] groundHits = new Collider2D[8];
    private Rigidbody2D rb;
    private Animator anim;
    private Collider2D bodyCollider;
    private PlayerJumpState jumpState;
    private float horizontalInput;
    private float verticalInput;
    private float normalGravity;
    private float jumpHoldRemaining;
    private bool jumpHeld;
    private bool jumpReleased;
    private bool isFacingRight;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        bodyCollider = GetComponent<Collider2D>();
        normalGravity = rb.gravityScale;
        isFacingRight = Mathf.Cos(transform.eulerAngles.y * Mathf.Deg2Rad) >= 0f;
        ResetMovementState();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        horizontalInput = Input.GetAxis("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");
        jumpHeld = Input.GetButton("Jump");
        if (Input.GetButtonDown("Jump")) jumpState.BufferPress(Time.time, jumpBufferTime);
        jumpReleased |= Input.GetButtonUp("Jump");
        anim.SetBool(Walking, Mathf.Abs(horizontalInput) > 0.1f);
        anim.SetBool(Grounded, isGrounded);
        anim.SetBool(Climbing, isClimbing);
        bool airborne = !isGrounded && !isClimbing;
        anim.SetBool(Jumping, airborne);
        anim.SetBool(WalkingJumping, airborne);
        if (isGrounded || isClimbing)
        {
            anim.ResetTrigger(Jump);
            anim.ResetTrigger(WalkingJump);
        }
    }

    private void FixedUpdate()
    {
        if (Time.timeScale <= 0f) return;
        UpdateGrounded();
        HandleMovement();
        HandleClimb();
        HandleJump();
        jumpReleased = false;
    }

    // Kept public for existing UnityEvent/API compatibility. Input is sampled in Update.
    public void HandleMovement()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f) return;
        rb.velocity = new Vector2(horizontalInput * speed, rb.velocity.y);
        if (Mathf.Abs(horizontalInput) > 0.01f && (horizontalInput > 0f) != isFacingRight)
        {
            isFacingRight = !isFacingRight;
            transform.Rotate(0f, 180f, 0f);
        }
    }

    private void UpdateGrounded()
    {
        Vector2 position = groundCheck != null ? (Vector2)groundCheck.position :
            new Vector2(bodyCollider.bounds.center.x, bodyCollider.bounds.min.y);
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(groundLayerMask);
        filter.useTriggers = false;
        int count = Physics2D.OverlapCircle(position, groundCheckRadius, filter, groundHits);
        isGrounded = false;
        for (int i = 0; i < count; i++)
            if (groundHits[i] != null && !groundHits[i].transform.IsChildOf(transform))
            {
                isGrounded = rb.velocity.y <= 0.05f;
                break;
            }
        jumpState.ObserveGround(isGrounded, Time.time);
    }

    private void HandleClimb()
    {
        Vector2 origin = ladderCheck != null ? (Vector2)ladderCheck.position : (Vector2)bodyCollider.bounds.center;
        bool touchesLadder = Physics2D.Raycast(origin, Vector2.up, ladderCheckDistance, ropeLayerMask).collider != null;
        // Stay attached while idle; releasing the axis should not make the player fall.
        isClimbing = touchesLadder && (isClimbing || Mathf.Abs(verticalInput) > 0.01f);
        rb.gravityScale = isClimbing ? 0f : normalGravity;
        if (isClimbing)
        {
            rb.velocity = new Vector2(rb.velocity.x, verticalInput * climbSpeed);
            jumpHoldRemaining = 0f;
            jumpState.Reset();
        }
    }

    private void HandleJump()
    {
        if (isClimbing) return;
        if (jumpState.TryConsume(Time.time, coyoteTime))
        {
            isGrounded = false;
            jumpHoldRemaining = jumpTime;
            rb.velocity = new Vector2(rb.velocity.x, jumpForce);
            anim.ResetTrigger(Jump);
            anim.ResetTrigger(WalkingJump);
            anim.SetTrigger(Mathf.Abs(horizontalInput) > 0.1f ? WalkingJump : Jump);
        }
        if (jumpReleased)
        {
            jumpHoldRemaining = 0f;
            if (rb.velocity.y > 0f)
                rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * jumpReleaseMultiplier);
        }
        if (jumpHeld && jumpHoldRemaining > 0f && rb.velocity.y > 0f)
        {
            rb.velocity = new Vector2(rb.velocity.x, jumpForce);
            jumpHoldRemaining = Mathf.Max(0f, jumpHoldRemaining - Time.fixedDeltaTime);
        }
    }

    public void ResetMovementState()
    {
        horizontalInput = verticalInput = jumpHoldRemaining = 0f;
        jumpHeld = jumpReleased = isGrounded = isClimbing = false;
        jumpState.Reset();
        if (rb != null) rb.gravityScale = normalGravity;
        if (anim != null)
        {
            anim.ResetTrigger(Jump);
            anim.ResetTrigger(WalkingJump);
            anim.SetBool(Walking, false);
            anim.SetBool(Grounded, false);
            anim.SetBool(Climbing, false);
            anim.SetBool(Jumping, false);
            anim.SetBool(WalkingJumping, false);
        }
    }

    private void OnDisable() => ResetMovementState();

    private void OnValidate()
    {
        groundCheckRadius = Mathf.Max(0.01f, groundCheckRadius);
        speed = Mathf.Max(0f, speed);
        jumpForce = Mathf.Max(0f, jumpForce);
        jumpTime = Mathf.Max(0f, jumpTime);
        climbSpeed = Mathf.Max(0f, climbSpeed);
        ladderCheckDistance = Mathf.Max(0.01f, ladderCheckDistance);
        coyoteTime = Mathf.Max(0f, coyoteTime);
        jumpBufferTime = Mathf.Max(0f, jumpBufferTime);
        jumpReleaseMultiplier = Mathf.Clamp01(jumpReleaseMultiplier);
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
        if (ladderCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(ladderCheck.position, Vector2.up * ladderCheckDistance);
        }
    }
}
