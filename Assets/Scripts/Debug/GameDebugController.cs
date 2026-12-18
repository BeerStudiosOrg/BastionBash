using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

public class GameDebugController : MonoBehaviour {
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerProfileManager profileManager;

#if UNITY_EDITOR
    private void Update() {
        if (Keyboard.current == null) return;

        if (Keyboard.current.xKey.wasPressedThisFrame && gameManager != null) {
            gameManager.StartWave(1);
        } else if (Keyboard.current.gKey.wasPressedThisFrame && profileManager != null) {
            profileManager.AddGold(500);
        }
    }
#endif
}
