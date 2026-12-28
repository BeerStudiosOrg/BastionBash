using UnityEngine;

public class BossMoveState : IState {
    private readonly IBossController boss;
    private float currentTimer;

    public BossMoveState(IBossController boss) {
        this.boss = boss;
    }

    public void Enter() {
        currentTimer = boss.AbilityCooldown;
        bool shouldWalk = !boss.HasTroopTargetInRange() && boss.transform.position.x > boss.StopPositionX;
        boss.FaceLeftOrCombatTarget();
        boss.SetMovingAnimation(shouldWalk);
    }

    public void Update() {
        BossColorShield shield = boss.ColorShield;
        if (shield != null && shield.IsStunned) {
            boss.SetMovingAnimation(false);
            return;
        }

        bool pauseAbilities = shield != null && shield.ShouldPauseAbilities;
        if (!pauseAbilities) {
            currentTimer -= Time.deltaTime;

            if (currentTimer <= 0f) {
                boss.SetMovingAnimation(false);
                boss.FaceLeftOrCombatTarget();
                boss.ChangeState(boss.GetSpecialAbilityState());
                return;
            }
        }

        if (boss.HasTroopTargetInRange()) {
            boss.SetMovingAnimation(false);
            boss.TickCombatAttack(Time.deltaTime);
            return;
        }

        Vector3 pos = boss.transform.position;
        if (pos.x > boss.StopPositionX) {
            boss.FaceLeftOrCombatTarget();
            boss.SetMovingAnimation(true);
            float speedMult = shield != null ? shield.MoveSpeedMultiplier : 1f;
            pos.x = Mathf.Max(boss.StopPositionX, pos.x - boss.MoveSpeed * speedMult * Time.deltaTime);
            boss.transform.position = pos;
        } else {
            boss.SetMovingAnimation(false);
            boss.TickCombatAttack(Time.deltaTime);
        }
    }

    public void Exit() { }
}
