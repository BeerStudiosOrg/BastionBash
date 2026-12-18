public class BossJumpState : IState {
    private SlimeQueen boss;

    public BossJumpState(SlimeQueen boss) {
        this.boss = boss;
    }

    public void Enter() {
        boss.ExecuteJumpAnimation(boss.ExecuteSlamAoE);
    }

    public void Update() { }

    public void Exit() { }
}