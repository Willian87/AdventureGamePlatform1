// Executes the production timing rules with explicit clocks. No Unity API stubs.
static class Program
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        passed++;
        Console.WriteLine("PASS: " + name);
    }

    public static void Main()
    {
        PlayerJumpState jump = new PlayerJumpState();
        jump.Reset();
        jump.BufferPress(0f, 0.12f);
        Check(!jump.TryConsume(0f, 0.1f), "Cannot jump before ever touching ground");
        jump.ObserveGround(true, 0f);
        Check(jump.TryConsume(0.01f, 0.1f), "Buffered press starts grounded jump");
        Check(!jump.TryConsume(0.01f, 0.1f), "One press cannot produce two jumps");
        jump.BufferPress(0.02f, 0.12f);
        jump.ObserveGround(true, 0.02f);
        Check(!jump.TryConsume(0.02f, 0.1f), "Lingering ground probe cannot rearm a consumed jump");
        jump.ObserveGround(false, 0.04f);
        jump.ObserveGround(true, 0.1f);
        Check(jump.TryConsume(0.1f, 0.1f), "A new landing rearms the ground jump");

        jump.Reset();
        jump.ObserveGround(true, 1f);
        jump.ObserveGround(false, 1.02f);
        jump.BufferPress(1.08f, 0.12f);
        Check(jump.TryConsume(1.08f, 0.1f), "Ledge grace accepts a late jump");
        jump.Reset();
        jump.ObserveGround(true, 1f);
        jump.ObserveGround(false, 1.02f);
        jump.BufferPress(1.2f, 0.12f);
        Check(!jump.TryConsume(1.2f, 0.1f), "Expired ledge grace rejects an air jump");
        jump.Reset();
        jump.BufferPress(2f, 0.12f);
        jump.ObserveGround(true, 2.08f);
        Check(jump.TryConsume(2.08f, 0.1f), "Press before landing is buffered");
        jump.Reset();
        jump.BufferPress(2f, 0.12f);
        jump.ObserveGround(true, 2.2f);
        Check(!jump.TryConsume(2.2f, 0.1f), "Expired buffered input does not jump on landing");
        jump.Reset();
        jump.ObserveGround(true, 3f);
        jump.BufferPress(3f, 1f);
        jump.Reset();
        Check(!jump.TryConsume(3f, 1f), "Respawn reset clears buffered presses and ground state");
        jump.ObserveGround(true, 4f);
        jump.BufferPress(4f, -1f);
        Check(jump.TryConsume(4f, -1f), "Zero/negative grace durations still allow a current grounded press");

        PlayerAttackState attack = new PlayerAttackState();
        attack.Reset();
        Check(!attack.TryConsumeHit(0f), "Animation event cannot attack while idle");
        Check(attack.TryStart(0f, 0.125f, 0.875f, 0.1f), "Attack starts when ready");
        Check(!attack.TryStart(0.01f, 0.125f, 0.875f, 0.1f), "Repeated input cannot stack active attacks");
        Check(!attack.TryConsumeHit(0.1f), "Strike cannot land before windup");
        Check(attack.TryConsumeHit(0.125f), "Strike lands at its intended time");
        Check(!attack.TryConsumeHit(0.125f), "Animation event and fallback cannot deal damage twice");
        Check(!attack.IsHitDue(0.5f), "Consumed strike stays consumed");
        attack.Advance(0.875f);
        Check(!attack.IsAttacking, "Attack ends at animation duration");
        Check(attack.TryStart(0.875f, 0.125f, 0.875f, 0.1f), "Short cooldown never truncates attack animation");
        attack.Reset();
        Check(attack.TryStart(1f, 0.1f, 0.3f, 1f), "Long recovery attack starts");
        attack.Advance(1.3f);
        Check(!attack.TryStart(1.5f, 0.1f, 0.3f, 1f), "Cooldown survives animation completion");
        Check(attack.TryStart(2f, 0.1f, 0.3f, 1f), "Attack becomes ready when recovery expires");
        attack.Reset();
        Check(!attack.TryConsumeHit(3f), "Death cancellation removes pending strike");
        Check(attack.TryStart(3f, 0.1f, 0.3f, 1f), "Respawn reset clears old cooldown");
        Check(attack.IsHitDue(4f) && attack.TryConsumeHit(4f), "Delayed frame still processes one pending strike");
        attack.Advance(4f);
        Check(!attack.IsAttacking && !attack.HitPending, "Delayed frame then closes the attack");
        attack.Reset();
        attack.TryStart(5f, 0.5f, 0.1f, 0f);
        attack.Advance(5.4f);
        Check(attack.IsAttacking, "Invalid short duration is extended through windup");
        Check(attack.TryConsumeHit(5.5f), "Extended attack can still strike");
        attack.Advance(5.52f);
        Check(!attack.IsAttacking, "Extended attack finishes cleanly");

        foreach (float frameStep in new[] { 1f / 30f, 1f / 60f, 1f / 144f })
        {
            attack.Reset();
            attack.TryStart(0f, 0.125f, 0.875f, 0.1f);
            int strikes = 0;
            for (float now = 0f; now < 2f; now += frameStep)
            {
                if (attack.IsHitDue(now) && attack.TryConsumeHit(now)) strikes++;
                attack.Advance(now);
            }
            Check(strikes == 1 && !attack.IsAttacking, $"Exactly one strike at simulated {MathF.Round(1f / frameStep)} FPS");
        }
        Console.WriteLine($"{passed} production player timing checks passed.");
    }
}
