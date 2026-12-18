public class BossSummonState : IState {
    private Necromancer boss;

    public BossSummonState(Necromancer boss) {
        this.boss = boss;
    }

    public void Enter() {
        boss.ExecuteCastAnimation(boss.ExecuteSummon);
    }

    public void Update() { }

    public void Exit() { }
}