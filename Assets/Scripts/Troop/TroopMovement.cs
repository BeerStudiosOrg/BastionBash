using UnityEngine;
using UnityEngine.Serialization;

public class TroopMovement : MonoBehaviour {
    [Header("Dependencies")]
    [Tooltip("Drag the child GameObject that contains all the sprites here.")]
    [FormerlySerializedAs("mySprite")]
    [SerializeField] private Transform visualRoot;

    [Header("Fallback Lane Boundaries")]
    [SerializeField] private float minLaneX = BattlefieldBounds.DefaultMinLaneX;
    [SerializeField] private float maxLaneX = BattlefieldBounds.DefaultMaxLaneX;

    private float moveDirection = 1f;
    private FloatStat currentMoveSpeed;
    private Vector3 baseVisualScale = Vector3.one;
    private bool scaleCached;

    private void Awake() {
        ResolveVisualRoot();
        CacheBaseScale();
    }

    private void ResolveVisualRoot() {
        if (visualRoot == null) {
            Transform candidate = transform.Find("VisualRoot");
            if (candidate != null) {
                visualRoot = candidate;
            } else if (transform.childCount > 0) {
                visualRoot = transform.GetChild(0);
            }
        }
    }

    private void CacheBaseScale() {
        if (scaleCached || visualRoot == null) return;
        baseVisualScale = new Vector3(
            Mathf.Max(0.01f, Mathf.Abs(visualRoot.localScale.x)),
            Mathf.Max(0.01f, Mathf.Abs(visualRoot.localScale.y)),
            Mathf.Max(0.01f, Mathf.Abs(visualRoot.localScale.z))
        );
        scaleCached = true;
    }

    public void Initialize(float direction, FloatStat speed) {
        ResolveVisualRoot();
        CacheBaseScale();
        moveDirection = Mathf.Approximately(direction, 0f) ? 1f : Mathf.Sign(direction);
        currentMoveSpeed = speed;
        ResetVisualPose(moveDirection);
    }

    public void ResetVisualPose(float direction) {
        ResolveVisualRoot();
        CacheBaseScale();
        if (visualRoot == null) return;

        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.identity;
        FaceDirection(direction);
    }

    public void FaceDirection(float direction) {
        ResolveVisualRoot();
        CacheBaseScale();
        if (visualRoot == null) return;

        float facing = Mathf.Approximately(direction, 0f) ? moveDirection : Mathf.Sign(direction);
        visualRoot.localScale = new Vector3(
            baseVisualScale.x * facing,
            baseVisualScale.y,
            baseVisualScale.z
        );
    }

    public void FacePosition(float worldX) {
        float dx = worldX - transform.position.x;
        if (Mathf.Abs(dx) > 0.04f) {
            FaceDirection(dx);
        }
    }

    public void Move() {
        if (currentMoveSpeed == null) return;

        GetActiveLaneBounds(out float activeMinX, out float activeMaxX, out _, out _);
        FaceDirection(moveDirection);
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x + moveDirection * currentMoveSpeed.Value * Time.deltaTime, activeMinX, activeMaxX);
        transform.position = pos;
    }

    public void MoveToward(Vector3 targetPosition, out bool didMove) {
        didMove = false;
        if (currentMoveSpeed == null) return;

        GetActiveLaneBounds(out float activeMinX, out float activeMaxX, out float activeMinY, out float activeMaxY);

        Vector3 prevPos = transform.position;
        Vector2 delta = (Vector2)targetPosition - (Vector2)prevPos;
        float distance = delta.magnitude;
        if (distance <= 0.05f) {
            return;
        }

        if (Mathf.Abs(delta.x) > 0.04f) {
            FaceDirection(delta.x);
        }

        float step = Mathf.Min(distance, currentMoveSpeed.Value * Time.deltaTime);
        Vector2 moveDir = delta / distance;
        Vector3 nextPos = prevPos + new Vector3(moveDir.x * step, moveDir.y * step, 0f);
        nextPos.x = Mathf.Clamp(nextPos.x, activeMinX, activeMaxX);
        nextPos.y = Mathf.Clamp(nextPos.y, activeMinY, activeMaxY);
        transform.position = nextPos;

        didMove = (nextPos - prevPos).sqrMagnitude > 0.000001f;
    }

    public void AdvanceToRallyOrHold(out bool didMove) {
        didMove = false;
        if (currentMoveSpeed == null) return;

        GetActiveLaneBounds(out float activeMinX, out float activeMaxX, out _, out _);
        float rallyX = Mathf.Clamp(BattlefieldBounds.GetForwardRallyX(moveDirection), activeMinX, activeMaxX);
        Vector3 prevPos = transform.position;

        if (moveDirection >= 0f && prevPos.x < rallyX - 0.08f) {
            FaceDirection(1f);
            float nextX = Mathf.Min(rallyX, prevPos.x + currentMoveSpeed.Value * Time.deltaTime);
            transform.position = new Vector3(nextX, prevPos.y, prevPos.z);
            didMove = Mathf.Abs(nextX - prevPos.x) > 0.0005f;
        } else if (moveDirection < 0f && prevPos.x > rallyX + 0.08f) {
            FaceDirection(-1f);
            float nextX = Mathf.Max(rallyX, prevPos.x - currentMoveSpeed.Value * Time.deltaTime);
            transform.position = new Vector3(nextX, prevPos.y, prevPos.z);
            didMove = Mathf.Abs(nextX - prevPos.x) > 0.0005f;
        } else {
            FaceDirection(moveDirection);
        }
    }

    private void GetActiveLaneBounds(out float activeMinX, out float activeMaxX, out float activeMinY, out float activeMaxY) {
        BattlefieldBounds.GetLaneXBounds(out activeMinX, out activeMaxX);
        BattlefieldBounds.GetLaneYBounds(out activeMinY, out activeMaxY);
        if (activeMinX > activeMaxX) {
            activeMinX = minLaneX;
            activeMaxX = maxLaneX;
        }
    }
}
