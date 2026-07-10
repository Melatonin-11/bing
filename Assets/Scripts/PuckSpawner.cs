using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;

public class PuckSpawner : MonoBehaviour
{
    [Header("Puck Prefabs")]
    public GameObject circlePuckPrefab;    // 圈玩家冰壶
    public GameObject crossPuckPrefab;     // ×玩家冰壶

    [Header("Spawn Settings")]
    public Transform spawnPoint;           // 生成点坐标
    public bool autoSpawnWhenReady = true;  // 是否自动生成
    public float stopThreshold = 0.3f;      // 静止判断阈值

    [Header("Game State")]
    public bool isCirclePlayerTurn = true; // 当前是否是圈玩家回合
    public bool isWaitingForPucksToStop = false; // 是否在等待冰壶停止
    public bool isDetectionEnabled = true; // 新增：是否启用检测

    [Header("Events")]
    public UnityEvent OnAllPucksStopped;   // 所有冰壶静止事件

    private List<GameObject> trackedPucks = new List<GameObject>();
    private float checkTimer = 0f;
    private const float CHECK_INTERVAL = 1f; // 1秒检测一次
    private bool wasAllStopped = false;    // 上次检测时是否全部静止

    void Start()
    {
        // 初始化追踪所有冰壶
        RefreshTrackedPucks();

        // 确保事件不为空
        if (OnAllPucksStopped == null)
            OnAllPucksStopped = new UnityEvent();
        TrySpawnPuck();
    }

    void Update()
    {
        // 如果检测被禁用，直接返回
        if (!isDetectionEnabled) return;

        // 每1秒检测一次
        checkTimer += Time.deltaTime;
        if (checkTimer >= CHECK_INTERVAL)
        {
            checkTimer = 0f;

            // 实时更新追踪列表
            RefreshTrackedPucks();

            // 检查冰壶静止状态并触发事件
            CheckPuckStoppedEvent();

            // 如果正在等待冰壶停止，检查是否可以生成
            if (isWaitingForPucksToStop && autoSpawnWhenReady)
            {
                CheckAndSpawnWhenReady();
            }
        }
    }

    // 检查冰壶静止状态并触发事件
    void CheckPuckStoppedEvent()
    {
        bool allStopped = CheckIfAllPucksStopped();

        // 如果从运动状态变为静止状态，触发事件
        if (allStopped && !wasAllStopped)
        {
            Debug.Log("所有冰壶已静止，触发事件");
            OnAllPucksStopped?.Invoke();
        }

        wasAllStopped = allStopped;
    }

    // 检查所有冰壶是否静止（不输出日志，仅供内部使用）
    bool CheckIfAllPucksStopped()
    {
        if (trackedPucks.Count == 0)
        {
            return true;
        }

        foreach (GameObject puck in trackedPucks)
        {
            if (puck == null) continue;

            Rigidbody rb = puck.GetComponent<Rigidbody>();
            if (rb != null)
            {
                float speed = rb.velocity.magnitude;
                if (speed > stopThreshold)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // 发射冰壶后调用，开始等待冰壶停止
    [ContextMenu("开始等待冰壶停止")]
    public void StartWaitingForPucksToStop()
    {
        // 先禁用检测1秒
        DisableDetectionForSeconds(1f);

        // 1秒后开始等待检测
        StartCoroutine(EnableWaitingAfterDelay(1f));

        Debug.Log("发射完成，1秒后开始检测冰壶静止状态");
    }

    IEnumerator EnableWaitingAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        isWaitingForPucksToStop = true;
        Debug.Log("开始检测冰壶是否静止...");
    }

    // 禁用检测一段时间
    public void DisableDetectionForSeconds(float seconds)
    {
        StartCoroutine(DisableDetectionCoroutine(seconds));
    }

    IEnumerator DisableDetectionCoroutine(float seconds)
    {
        isDetectionEnabled = false;
        Debug.Log($"检测已禁用，{seconds}秒后重新启用");
        yield return new WaitForSeconds(seconds);
        isDetectionEnabled = true;
        Debug.Log("检测已重新启用");
    }

    // 检查并生成冰壶
    void CheckAndSpawnWhenReady()
    {
        if (CanSpawnPuck())
        {
            Debug.Log("所有冰壶已静止，1秒后生成下一个冰壶");
            StartCoroutine(SpawnPuckAfterDelay(1f));
            isWaitingForPucksToStop = false;
        }
    }

    IEnumerator SpawnPuckAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        SpawnPuck();
    }

    // 外部调用生成冰壶（需要先检查是否可以生成）
    [ContextMenu("尝试生成冰壶")]
    public void TrySpawnPuck()
    {
        if (CanSpawnPuck())
        {
            SpawnPuck();
        }
        else
        {
            Debug.Log("无法生成冰壶：仍有冰壶在运动中");
        }
    }

    // 强制生成冰壶（不检查条件）
    [ContextMenu("强制生成冰壶")]
    public void ForceSpawnPuck()
    {
        SpawnPuck();
    }

    // 检查是否可以生成新冰壶
    public bool CanSpawnPuck()
    {
        if (trackedPucks.Count == 0)
        {
            Debug.Log("没有检测到冰壶，可以生成");
            return true;
        }

        bool allStopped = true;

        foreach (GameObject puck in trackedPucks)
        {
            if (puck == null) continue;

            Rigidbody rb = puck.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // 只检查线速度，不考虑角速度
                float speed = rb.velocity.magnitude;

                if (speed > stopThreshold)
                {
                    Debug.Log($"冰壶 {puck.name} 还在运动中 - 速度: {speed:F2}");
                    allStopped = false;
                    break;
                }
                else
                {
                    Debug.Log($"冰壶 {puck.name} 已静止 - 速度: {speed:F2}");
                }
            }
        }

        if (allStopped)
        {
            Debug.Log("所有冰壶都已静止！");
        }

        return allStopped;
    }

    void SpawnPuck()
    {
        if (spawnPoint == null)
        {
            Debug.LogError("生成点未设置！");
            return;
        }

        // 确定要生成的冰壶预制体
        GameObject puckPrefab = isCirclePlayerTurn ? circlePuckPrefab : crossPuckPrefab;

        // 在指定位置生成真实冰壶
        GameObject newPuck = Instantiate(puckPrefab, spawnPoint.position, Quaternion.identity);
        newPuck.name = isCirclePlayerTurn ? "CirclePuck" : "CrossPuck";

        // 确保物理组件正确设置
        Rigidbody rb = newPuck.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        Collider col = newPuck.GetComponent<Collider>();
        if (col != null) col.enabled = true;

        // 添加到追踪列表
        trackedPucks.Add(newPuck);

        Debug.Log($"在位置 {spawnPoint.position} 生成 {(isCirclePlayerTurn ? "圈" : "叉")} 玩家冰壶");

        // 启用新冰壶的发射器
        PuckLauncher launcher = newPuck.GetComponent<PuckLauncher>();
        if (launcher != null)
        {
            // 设置对当前生成器的引用
            launcher.puckSpawner = this;
            launcher.EnableLauncher();
        }

        // 切换到下一个玩家
        SwitchPlayerTurn();

        // 设置等待状态为false，因为刚生成的冰壶需要被发射
        isWaitingForPucksToStop = false;

        // 重置静止状态检测
        wasAllStopped = false;
    }

    void SwitchPlayerTurn()
    {
        isCirclePlayerTurn = !isCirclePlayerTurn;
        Debug.Log($"切换到 {(isCirclePlayerTurn ? "圈" : "叉")} 玩家回合");
    }

    // 刷新追踪的冰壶列表
    void RefreshTrackedPucks()
    {
        // 清理空引用
        trackedPucks.RemoveAll(puck => puck == null);

        // 查找所有Tag为"X"和"O"的物体
        GameObject[] xPucks = GameObject.FindGameObjectsWithTag("X");
        GameObject[] oPucks = GameObject.FindGameObjectsWithTag("O");

        // 添加新发现的冰壶
        foreach (GameObject puck in xPucks)
        {
            if (!trackedPucks.Contains(puck))
            {
                trackedPucks.Add(puck);
                Debug.Log($"添加新冰壶到追踪列表: {puck.name} (X)");
            }
        }

        foreach (GameObject puck in oPucks)
        {
            if (!trackedPucks.Contains(puck))
            {
                trackedPucks.Add(puck);
                Debug.Log($"添加新冰壶到追踪列表: {puck.name} (O)");
            }
        }
    }

    // 强制检查当前运动状态（供外部调用）
    [ContextMenu("检查冰壶运动状态")]
    public void CheckPuckMovement()
    {
        if (CanSpawnPuck())
        {
            Debug.Log("所有冰壶已静止，可以生成新冰壶");
        }
        else
        {
            Debug.Log("仍有冰壶在运动中");
        }
    }

    // 设置静止阈值
    public void SetStopThreshold(float threshold)
    {
        stopThreshold = threshold;
        Debug.Log($"静止阈值设置为: {threshold}");
    }

    // 公共方法供其他脚本调用
    [ContextMenu("设置为圈玩家回合")]
    public void SetCirclePlayerTurn()
    {
        isCirclePlayerTurn = true;
        Debug.Log("强制设置为圈玩家回合");
    }

    [ContextMenu("设置为叉玩家回合")]
    public void SetCrossPlayerTurn()
    {
        isCirclePlayerTurn = false;
        Debug.Log("强制设置为叉玩家回合");
    }

    // 设置生成点位置
    public void SetSpawnPoint(Transform newSpawnPoint)
    {
        spawnPoint = newSpawnPoint;
    }

    public void SetSpawnPoint(Vector3 newPosition)
    {
        if (spawnPoint == null)
        {
            GameObject tempPoint = new GameObject("TempSpawnPoint");
            spawnPoint = tempPoint.transform;
        }
        spawnPoint.position = newPosition;
    }

    // 强制生成特定玩家的冰壶（不切换回合）
    [ContextMenu("强制生成圈玩家冰壶")]
    public void SpawnCirclePuck()
    {
        SpawnSpecificPuck(true);
    }

    [ContextMenu("强制生成叉玩家冰壶")]
    public void SpawnCrossPuck()
    {
        SpawnSpecificPuck(false);
    }

    private void SpawnSpecificPuck(bool spawnCirclePuck)
    {
        if (spawnPoint == null)
        {
            Debug.LogError("生成点未设置！");
            return;
        }

        GameObject puckPrefab = spawnCirclePuck ? circlePuckPrefab : crossPuckPrefab;
        GameObject newPuck = Instantiate(puckPrefab, spawnPoint.position, Quaternion.identity);
        newPuck.name = spawnCirclePuck ? "CirclePuck" : "CrossPuck";

        Rigidbody rb = newPuck.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // 添加到追踪列表
        trackedPucks.Add(newPuck);

        Debug.Log($"强制生成 {(spawnCirclePuck ? "圈" : "叉")} 玩家冰壶");

        // 重置静止状态检测
        wasAllStopped = false;
    }
}