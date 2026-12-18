public class BossHornState : IState {
    private GoblinKing boss;

    public BossHornState(GoblinKing boss) {
        this.boss = boss;
    }

    public void Enter() {
        boss.ExecuteHornAnimation(boss.ExecuteHornBuffAndSpawn);
    }

    public void Update() { }

    public void Exit() { }
}