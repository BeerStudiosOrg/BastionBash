public class BossTitanStrikeState : IState {
    private BoneTitan boss;
    private bool isStomp;

    public BossTitanStrikeState(BoneTitan boss, bool isStomp) {
        this.boss = boss;
        this.isStomp = isStomp;
    }

    public void Enter() {
        // Route to the correct mechanical execution based on the flag
        if (isStomp) {
            boss.ExecuteAttackAnimation(true, boss.ApplyStompImpact, () => boss.ChangeState(new BossMoveState(boss)));
        } else {
            boss.ExecuteAttackAnimation(false, boss.ApplyCleaveImpact, () => boss.ChangeState(new BossMoveState(boss)));
        }
    }

    public void Update() { }
    public void Exit() { }
}