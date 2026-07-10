using UnityEngine;

public class PuckLauncher : MonoBehaviour
{
    [Header("Launch Settings")]
    public float maxPower = 20f;
    public float powerMultiplier = 0.1f;
    public float minDragDistance = 10f; // 最小拖拽距离，避免太近的误操作
    public LineRenderer aimLine;
    public PuckSpawner puckSpawner;

    [Header("Smooth Settings")]
    public float rotationSmoothness = 8f;
    public float powerSmoothness = 8f;

    [Header("Direction Settings")]
    public bool useFixedDirections = false; // 是否使用固定方向（类似吸附效果）
    public int fixedDirectionCount = 8; // 固定方向数量（8个方向）
    public float directionSnapThreshold = 15f; // 方向吸附阈值（角度）

    private bool isAiming = false;
    private bool hasLaunched = false;
    private Vector3 startMousePos;
    private Vector3 currentDirection;
    private float smoothedPower;
    private Rigidbody puckRb;
    private Camera mainCamera;
    private Vector3 initialForward;

    void Start()
    {
        puckRb = GetComponent<Rigidbody>();
        mainCamera = Camera.main;
        initialForward = -transform.forward; // 默认向后发射
        currentDirection = initialForward;
        smoothedPower = 0f;

        // 自动查找PuckSpawner
        if (puckSpawner == null)
        {
            puckSpawner = FindObjectOfType<PuckSpawner>();
            if (puckSpawner != null)
            {
                Debug.Log("自动找到PuckSpawner: " + puckSpawner.name);
            }
            else
            {
                Debug.LogError("未找到PuckSpawner！请手动赋值。");
            }
        }

        if (aimLine != null)
        {
            aimLine.positionCount = 2;
            aimLine.enabled = false;
        }
    }

    void OnMouseDown()
    {
        if (hasLaunched) return;

        if (puckRb.velocity.magnitude < 0.1f)
        {
            isAiming = true;
            startMousePos = Input.mousePosition;
            currentDirection = initialForward;
            smoothedPower = 0f;

            if (aimLine != null)
            {
                aimLine.enabled = true;
                UpdateAimLineVisual(0f);
            }
            Debug.Log("开始瞄准");
        }
    }

    void OnMouseUp()
    {
        if (hasLaunched || !isAiming) return;

        // 检查拖拽距离是否足够
        Vector3 pullVector = startMousePos - Input.mousePosition;
        if (pullVector.magnitude < minDragDistance)
        {
            // 拖拽距离太小，取消瞄准
            isAiming = false;
            if (aimLine != null) aimLine.enabled = false;
            Debug.Log("拖拽距离太小，取消发射");
            return;
        }

        LaunchPuck();
        if (aimLine != null) aimLine.enabled = false;
        isAiming = false;
        Debug.Log("发射冰壶，力量: " + smoothedPower);

        // 标记为已发射，并禁用脚本
        hasLaunched = true;
        enabled = false;

        // 通知冰壶生成器开始等待冰壶停止
        if (puckSpawner != null)
        {
            puckSpawner.StartWaitingForPucksToStop();
        }
    }

    void Update()
    {
        if (hasLaunched) return;

        if (isAiming)
        {
            UpdateAiming();
        }
    }

    void UpdateAiming()
    {
        Vector3 currentMousePos = Input.mousePosition;
        Vector3 pullVector = startMousePos - currentMousePos;

        // 计算拖拽距离（忽略Y轴）
        Vector2 dragVector = new Vector2(pullVector.x, pullVector.y);
        float dragDistance = dragVector.magnitude;

        // 如果拖拽距离太小，使用默认方向
        if (dragDistance < minDragDistance)
        {
            currentDirection = initialForward;
            smoothedPower = 0f;
            UpdateAimLine();
            return;
        }

        // 计算屏幕空间的方向（从冰壶指向拖拽方向）
        Vector2 screenDirection = dragVector.normalized;

        // 将屏幕方向转换为世界方向
        Vector3 worldDirection = CalculateWorldDirection(screenDirection);

        // 方向吸附处理
        if (useFixedDirections)
        {
            worldDirection = SnapToFixedDirection(worldDirection);
        }

        // 平滑插值方向
        currentDirection = Vector3.Slerp(currentDirection, worldDirection, Time.deltaTime * rotationSmoothness);

        // 计算力量（基于拖拽距离，减去最小距离）
        float effectiveDragDistance = Mathf.Max(0, dragDistance - minDragDistance);
        float targetPower = Mathf.Clamp(effectiveDragDistance * powerMultiplier, 0, maxPower);

        // 平滑插值力量
        smoothedPower = Mathf.Lerp(smoothedPower, targetPower, Time.deltaTime * powerSmoothness);

        // 更新瞄准线
        UpdateAimLine();

        Debug.Log($"瞄准 - 力量: {smoothedPower:F1}, 方向: {currentDirection}");
    }

    Vector3 CalculateWorldDirection(Vector2 screenDirection)
    {
        // 获取相机的前向和右向向量（忽略Y轴）
        Vector3 cameraForward = mainCamera.transform.forward;
        cameraForward.y = 0;
        cameraForward.Normalize();

        Vector3 cameraRight = mainCamera.transform.right;
        cameraRight.y = 0;
        cameraRight.Normalize();

        // 组合世界方向
        return (cameraRight * screenDirection.x + cameraForward * screenDirection.y).normalized;
    }

    Vector3 SnapToFixedDirection(Vector3 direction)
    {
        if (!useFixedDirections) return direction;

        // 计算当前方向与固定方向的夹角
        float bestDot = -1f;
        Vector3 bestDirection = direction;

        for (int i = 0; i < fixedDirectionCount; i++)
        {
            float angle = i * 360f / fixedDirectionCount;
            Vector3 fixedDir = Quaternion.Euler(0, angle, 0) * initialForward;

            float dot = Vector3.Dot(direction, fixedDir);
            if (dot > bestDot)
            {
                bestDot = dot;
                bestDirection = fixedDir;
            }
        }

        // 只有当夹角足够小时才吸附
        float angleToBest = Vector3.Angle(direction, bestDirection);
        return angleToBest <= directionSnapThreshold ? bestDirection : direction;
    }

    void UpdateAimLine()
    {
        if (aimLine == null) return;

        aimLine.SetPosition(0, transform.position);
        Vector3 endPoint = transform.position + currentDirection * (smoothedPower / maxPower) * 3f;
        aimLine.SetPosition(1, endPoint);

        // 更新视觉反馈
        float powerRatio = smoothedPower / maxPower;
        UpdateAimLineVisual(powerRatio);
    }

    void UpdateAimLineVisual(float powerRatio)
    {
        if (aimLine == null) return;

        // 根据力量调整宽度
        aimLine.widthMultiplier = Mathf.Lerp(0.1f, 0.3f, powerRatio);

        // 根据力量调整颜色（绿到红）
        Gradient colorGradient = new Gradient();
        Color lineColor = Color.Lerp(Color.green, Color.red, powerRatio);
        colorGradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(lineColor, 0f), new GradientColorKey(lineColor, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.3f, 1f) }
        );
        aimLine.colorGradient = colorGradient;
    }

    void LaunchPuck()
    {
        // 使用平滑后的方向和力量进行发射
        puckRb.AddForce(currentDirection * smoothedPower, ForceMode.VelocityChange);
        Debug.Log($"发射 - 最终力量: {smoothedPower:F1}, 方向: {currentDirection}");
    }

    // 公共方法：重新启用发射器
    public void EnableLauncher()
    {
        hasLaunched = false;
        enabled = true;
        currentDirection = initialForward;
        smoothedPower = 0f;

        // 重置物理状态
        if (puckRb != null)
        {
            puckRb.velocity = Vector3.zero;
            puckRb.angularVelocity = Vector3.zero;
        }

        if (aimLine != null)
        {
            aimLine.enabled = false;
        }

        Debug.Log("冰壶发射器已启用");
    }

    // 公共方法：强制禁用发射器
    public void DisableLauncher()
    {
        hasLaunched = true;
        enabled = false;
        if (aimLine != null) aimLine.enabled = false;
        isAiming = false;
        Debug.Log("冰壶发射器已禁用");
    }

    // 调试方法：在Scene视图中显示方向
    void OnDrawGizmos()
    {
        if (isAiming && Application.isPlaying)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + currentDirection * 2f);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + currentDirection * (smoothedPower / maxPower) * 2f, 0.1f);
        }
    }
}