using System;

/// <summary>Frame-rate-independent jump input buffering and ledge grace time.</summary>
public struct PlayerJumpState
{
    private bool buffered;
    private bool wasGrounded;
    private bool groundJumpAvailable;
    private float pressExpiresAt;
    private float lastGroundedAt;

    public void Reset()
    {
        buffered = wasGrounded = groundJumpAvailable = false;
        pressExpiresAt = lastGroundedAt = float.NegativeInfinity;
    }

    public void BufferPress(float now, float bufferDuration)
    {
        buffered = true;
        pressExpiresAt = now + Math.Max(0f, bufferDuration);
    }

    public void ObserveGround(bool grounded, float now)
    {
        if (grounded)
        {
            if (!wasGrounded) groundJumpAvailable = true;
            lastGroundedAt = now;
        }
        wasGrounded = grounded;
    }

    public bool TryConsume(float now, float coyoteTime)
    {
        if (!buffered || now > pressExpiresAt || !groundJumpAvailable ||
            now - lastGroundedAt > Math.Max(0f, coyoteTime)) return false;
        buffered = false;
        groundJumpAvailable = false;
        return true;
    }
}
