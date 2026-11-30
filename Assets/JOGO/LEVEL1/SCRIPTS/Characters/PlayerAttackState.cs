using System;

/// <summary>One strike per attack, with scaled-time windup, animation and cooldown.</summary>
public struct PlayerAttackState
{
    public bool IsAttacking { get; private set; }
    public bool HitPending { get; private set; }
    private float hitAt;
    private float endsAt;
    private float nextAllowedAt;

    public bool TryStart(float now, float windup, float duration, float cooldown)
    {
        if (IsAttacking || now < nextAllowedAt) return false;
        windup = Math.Max(0f, windup);
        duration = Math.Max(windup + 0.01f, duration);
        hitAt = now + windup;
        endsAt = now + duration;
        nextAllowedAt = now + Math.Max(duration, cooldown);
        IsAttacking = HitPending = true;
        return true;
    }

    public bool IsHitDue(float now) => IsAttacking && HitPending && now >= hitAt;

    public bool TryConsumeHit(float now)
    {
        if (!IsHitDue(now)) return false;
        HitPending = false;
        return true;
    }

    public void Advance(float now)
    {
        if (IsAttacking && now >= endsAt)
        {
            IsAttacking = false;
            HitPending = false;
        }
    }

    public void Reset()
    {
        IsAttacking = HitPending = false;
        nextAllowedAt = float.NegativeInfinity;
    }
}
