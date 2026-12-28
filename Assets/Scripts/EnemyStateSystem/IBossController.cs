using UnityEngine;

public interface IBossController {
    Transform transform { get; }
    float MoveSpeed { get; }
    float AbilityCooldown { get; }
    float StopPositionX { get; }
    float EngageRange { get; }
    bool IsActionBusy { get; }
    BossColorShield ColorShield { get; }

    void ChangeState(IState newState);
    IState GetSpecialAbilityState();
    void SetMovingAnimation(bool isMoving);
    bool HasTroopTargetInRange();
    void FaceLeftOrCombatTarget();
    void TickCombatAttack(float deltaTime);
    void TickSiegeAttack(float deltaTime);
    void ForceDespawn();
}
