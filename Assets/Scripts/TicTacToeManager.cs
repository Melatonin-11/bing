using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;

public class TicTacToeManager : MonoBehaviour
{
    [Header("Grid Settings")]
    public Vector3 gridCenter = Vector3.zero;
    public float cellSize = 3f;
    public float gridHeight = 0.1f;

    [Header("Display Prefabs")]
    public GameObject xDisplayPrefab;
    public GameObject oDisplayPrefab;
    public GameObject gridLinePrefab;

    [Header("Victory UI Prefabs")]
    public GameObject xVictoryUIPrefab;  // X玩家胜利UI预制体
    public GameObject oVictoryUIPrefab;  // O玩家胜利UI预制体
    public GameObject drawUIPrefab;      // 平局UI预制体

    [Header("UI Settings")]
    public Transform uiParent;          // UI父节点，如果不设置则创建在Canvas下
    public Vector3 uiOffset = new Vector3(0, 0, 0); // UI位置偏移

    [Header("Game State")]
    public PlayerType[,] gridState = new PlayerType[3, 3];
    public PlayerType currentWinner = PlayerType.None;
    public bool gameOver = false;

    [Header("Events")]
    public UnityEvent<PlayerType> OnGameWon;
    public UnityEvent OnGameDraw;

    [Header("Debug Settings")]
    public bool showDebugLogs = true;
    public bool drawGizmos = true;

    private List<GameObject> displayObjects = new List<GameObject>();
    private List<GameObject> gridLineObjects = new List<GameObject>();
    private GameObject currentVictoryUI; // 当前显示的胜利UI
    private float checkTimer = 0f;
    private const float CHECK_INTERVAL = 0.3f;
    private bool needsWinCheck = false;

    public enum PlayerType
    {
        None,
        X,
        O
    }

    void Start()
    {
        InitializeGrid();
        CreateGridVisual();

        PuckSpawner spawner = FindObjectOfType<PuckSpawner>();
        if (spawner != null)
        {
            spawner.OnAllPucksStopped.AddListener(OnAllPucksStopped);
            Debug.Log("已订阅冰壶静止事件");
        }

        if (OnGameWon == null) OnGameWon = new UnityEvent<PlayerType>();
        if (OnGameDraw == null) OnGameDraw = new UnityEvent();

        // 自动查找UI父节点
        if (uiParent == null)
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas != null)
            {
                uiParent = canvas.transform;
                Debug.Log("已自动设置UI父节点为Canvas");
            }
        }
    }

    void Update()
    {
        if (gameOver) return;

        checkTimer += Time.deltaTime;
        if (checkTimer >= CHECK_INTERVAL)
        {
            checkTimer = 0f;

            CheckGridState();

            if (needsWinCheck)
            {
                if (showDebugLogs) Debug.Log("触发胜利条件检查");
                CheckWinCondition();
                needsWinCheck = false;
            }
        }
    }

    void OnAllPucksStopped()
    {
        if (gameOver) return;

        if (showDebugLogs) Debug.Log("收到冰壶静止事件，准备检查胜利条件");
        needsWinCheck = true;
    }

    void InitializeGrid()
    {
        for (int x = 0; x < 3; x++)
        {
            for (int y = 0; y < 3; y++)
            {
                gridState[x, y] = PlayerType.None;
            }
        }
    }

    void CreateGridVisual()
    {
        for (int i = 1; i <= 2; i++)
        {
            // 垂直线
            Vector3 verticalLinePos = gridCenter + new Vector3(i * cellSize - cellSize * 1.5f, gridHeight, 0);
            GameObject verticalLine = Instantiate(gridLinePrefab, verticalLinePos, Quaternion.identity);
            verticalLine.transform.localScale = new Vector3(0.1f, 0.1f, cellSize * 3);
            gridLineObjects.Add(verticalLine);

            // 水平线
            Vector3 horizontalLinePos = gridCenter + new Vector3(0, gridHeight, i * cellSize - cellSize * 1.5f);
            GameObject horizontalLine = Instantiate(gridLinePrefab, horizontalLinePos, Quaternion.identity);
            horizontalLine.transform.localScale = new Vector3(cellSize * 3, 0.1f, 0.1f);
            gridLineObjects.Add(horizontalLine);
        }
    }

    void CheckGridState()
    {
        bool anyChange = false;

        for (int x = 0; x < 3; x++)
        {
            for (int y = 0; y < 3; y++)
            {
                Vector3 cellCenter = GetCellWorldPosition(x, y);
                PlayerType previousOwner = gridState[x, y];
                PlayerType newOwner = CheckCellOwnership(cellCenter);

                if (previousOwner != newOwner)
                {
                    gridState[x, y] = newOwner;
                    UpdateCellDisplay(x, y, newOwner);
                    anyChange = true;

                    if (showDebugLogs)
                        Debug.Log($"格子 ({x}, {y}) 状态变化: {previousOwner} -> {newOwner}");
                }
            }
        }

        if (anyChange && showDebugLogs)
        {
            Debug.Log("网格状态已更新");
            PrintGridState();
        }
    }

    PlayerType CheckCellOwnership(Vector3 cellCenter)
    {
        Vector3 halfExtents = new Vector3(cellSize * 0.5f, 2f, cellSize * 0.5f);
        Collider[] colliders = Physics.OverlapBox(cellCenter, halfExtents);

        float xScore = 0f;
        float oScore = 0f;

        foreach (Collider col in colliders)
        {
            if (col == null) continue;

            // 计算物体在格子内的"影响力分数"
            float influenceScore = CalculateInfluenceScore(col, cellCenter, halfExtents);

            if (col.CompareTag("X"))
            {
                xScore += influenceScore;
                if (showDebugLogs) Debug.Log($"X物体 {col.name} 影响力: {influenceScore:F2}");
            }
            else if (col.CompareTag("O"))
            {
                oScore += influenceScore;
                if (showDebugLogs) Debug.Log($"O物体 {col.name} 影响力: {influenceScore:F2}");
            }
        }

        if (showDebugLogs && (xScore > 0 || oScore > 0))
            Debug.Log($"格子 ({cellCenter.x:F1}, {cellCenter.z:F1}) - X分数: {xScore:F2}, O分数: {oScore:F2}");

        // 使用相对优势判断，而不是固定阈值
        float totalScore = xScore + oScore;
        if (totalScore < 0.05f) // 总影响力太小，认为格子为空
            return PlayerType.None;

        float xRatio = xScore / totalScore;
        float oRatio = oScore / totalScore;

        // 只有当某一方明显占优时才判定归属
        if (xRatio > 0.6f)
            return PlayerType.X;
        else if (oRatio > 0.6f)
            return PlayerType.O;
        else
            return PlayerType.None; // 双方差距不大，保持为空
    }

    float CalculateInfluenceScore(Collider collider, Vector3 cellCenter, Vector3 cellHalfExtents)
    {
        if (collider == null) return 0f;

        // 方法1: 基于重叠体积计算
        float volumeScore = CalculateOverlapVolume(collider, cellCenter, cellHalfExtents);

        // 方法2: 基于中心距离计算（距离越近影响力越大）
        float distanceScore = CalculateDistanceScore(collider, cellCenter, cellHalfExtents);

        // 方法3: 基于物体大小计算
        float sizeScore = CalculateColliderArea(collider) * 0.1f; // 缩放系数

        // 组合分数（可以根据需要调整权重）
        return volumeScore * 0.7f + distanceScore * 0.2f + sizeScore * 0.1f;
    }

    float CalculateOverlapVolume(Collider collider, Vector3 cellCenter, Vector3 cellHalfExtents)
    {
        // 简化的重叠计算：基于边界框重叠
        Bounds cellBounds = new Bounds(cellCenter, cellHalfExtents * 2f);
        Bounds objectBounds = collider.bounds;

        // 计算重叠的边界
        Vector3 minOverlap = Vector3.Max(cellBounds.min, objectBounds.min);
        Vector3 maxOverlap = Vector3.Min(cellBounds.max, objectBounds.max);

        // 计算重叠体积
        Vector3 overlapSize = Vector3.Max(Vector3.zero, maxOverlap - minOverlap);
        float overlapVolume = overlapSize.x * overlapSize.z; // 只考虑XZ平面

        return overlapVolume;
    }

    float CalculateDistanceScore(Collider collider, Vector3 cellCenter, Vector3 cellHalfExtents)
    {
        // 物体中心到格子中心的距离
        float distance = Vector3.Distance(collider.bounds.center, cellCenter);

        // 格子对角线长度的一半作为参考距离
        float maxDistance = new Vector2(cellHalfExtents.x, cellHalfExtents.z).magnitude;

        // 距离越近，分数越高（线性衰减）
        return Mathf.Max(0, 1f - (distance / maxDistance));
    }

    float CalculateColliderArea(Collider collider)
    {
        if (collider == null) return 0f;

        if (collider is SphereCollider sphereCollider)
        {
            float radius = sphereCollider.radius * Mathf.Max(
                collider.transform.lossyScale.x,
                collider.transform.lossyScale.z
            );
            return Mathf.PI * radius * radius;
        }
        else if (collider is BoxCollider boxCollider)
        {
            Vector3 size = Vector3.Scale(boxCollider.size, collider.transform.lossyScale);
            return size.x * size.z;
        }
        else if (collider is CapsuleCollider capsuleCollider)
        {
            float radius = capsuleCollider.radius * Mathf.Max(
                collider.transform.lossyScale.x,
                collider.transform.lossyScale.z
            );
            return Mathf.PI * radius * radius;
        }
        else
        {
            Bounds bounds = collider.bounds;
            return bounds.size.x * bounds.size.z;
        }
    }

    void UpdateCellDisplay(int gridX, int gridY, PlayerType owner)
    {
        // 移除旧的显示对象
        RemoveOldDisplay(gridX, gridY);

        if (owner != PlayerType.None)
        {
            Vector3 displayPos = GetCellWorldPosition(gridX, gridY);
            displayPos.y = gridHeight + 0.1f;

            GameObject displayPrefab = owner == PlayerType.X ? xDisplayPrefab : oDisplayPrefab;
            if (displayPrefab != null)
            {
                // 创建旋转角度：X轴旋转-90度
                Quaternion rotation = Quaternion.Euler(-90f, 0f, 0f);
                GameObject displayObj = Instantiate(displayPrefab, displayPos, rotation);
                displayObj.name = $"Display_{gridX}_{gridY}_{owner}";
                displayObjects.Add(displayObj);

                if (showDebugLogs)
                    Debug.Log($"生成显示对象: {displayObj.name} 位置: {displayPos} 旋转: {-90f}度");
            }
        }
    }

    void RemoveOldDisplay(int gridX, int gridY)
    {
        for (int i = displayObjects.Count - 1; i >= 0; i--)
        {
            if (displayObjects[i] == null)
            {
                displayObjects.RemoveAt(i);
                continue;
            }

            if (displayObjects[i].name.Contains($"_{gridX}_{gridY}_"))
            {
                Destroy(displayObjects[i]);
                displayObjects.RemoveAt(i);
            }
        }
    }

    void CheckWinCondition()
    {
        if (showDebugLogs) Debug.Log("开始检查胜利条件...");

        for (int i = 0; i < 3; i++)
        {
            if (CheckLine(gridState[0, i], gridState[1, i], gridState[2, i]))
            {
                DeclareWinner(gridState[0, i]);
                return;
            }

            if (CheckLine(gridState[i, 0], gridState[i, 1], gridState[i, 2]))
            {
                DeclareWinner(gridState[i, 0]);
                return;
            }
        }

        if (CheckLine(gridState[0, 0], gridState[1, 1], gridState[2, 2]))
        {
            DeclareWinner(gridState[0, 0]);
            return;
        }

        if (CheckLine(gridState[2, 0], gridState[1, 1], gridState[0, 2]))
        {
            DeclareWinner(gridState[2, 0]);
            return;
        }

        if (IsGridFull())
        {
            DeclareDraw();
        }
        else
        {
            if (showDebugLogs) Debug.Log("暂无胜利条件，游戏继续");
        }
    }

    bool CheckLine(PlayerType a, PlayerType b, PlayerType c)
    {
        return a != PlayerType.None && a == b && b == c;
    }

    bool IsGridFull()
    {
        for (int x = 0; x < 3; x++)
        {
            for (int y = 0; y < 3; y++)
            {
                if (gridState[x, y] == PlayerType.None)
                    return false;
            }
        }
        return true;
    }

    void DeclareWinner(PlayerType winner)
    {
        if (winner == PlayerType.None || gameOver) return;

        currentWinner = winner;
        gameOver = true;
        Debug.Log($"🎯🎯 游戏结束！获胜者: {winner}");

        // 生成胜利结算UI
        ShowVictoryUI(winner);

        OnGameWon?.Invoke(winner);
    }

    void DeclareDraw()
    {
        gameOver = true;
        Debug.Log("🤝🤝 游戏结束！平局！");

        // 生成平局结算UI
        ShowDrawUI();

        OnGameDraw?.Invoke();
    }

    /// <summary>
    /// 显示胜利结算UI
    /// </summary>
    /// <param name="winner">获胜玩家类型</param>
    void ShowVictoryUI(PlayerType winner)
    {
        // 清除之前可能存在的UI
        ClearVictoryUI();

        GameObject victoryUIPrefab = winner == PlayerType.X ? xVictoryUIPrefab : oVictoryUIPrefab;

        if (victoryUIPrefab != null)
        {
            // 直接设置位置为(0,0,0)
            Vector3 uiPosition = Vector3.zero;
            currentVictoryUI = Instantiate(victoryUIPrefab, uiPosition, Quaternion.identity);

            if (uiParent != null)
            {
                currentVictoryUI.transform.SetParent(uiParent, false);
                // 如果设置了父节点，需要重置局部位置
                currentVictoryUI.transform.localPosition = Vector3.zero;
            }

            Debug.Log($"生成胜利结算UI: {winner}玩家获胜 位置: {uiPosition}");
        }
        else
        {
            Debug.LogWarning($"未设置{winner}玩家的胜利UI预制体");
        }
    }

    /// <summary>
    /// 显示平局结算UI
    /// </summary>
    void ShowDrawUI()
    {
        // 清除之前可能存在的UI
        ClearVictoryUI();

        if (drawUIPrefab != null)
        {
            // 直接设置位置为(0,0,0)
            Vector3 uiPosition = Vector3.zero;
            currentVictoryUI = Instantiate(drawUIPrefab, uiPosition, Quaternion.identity);

            if (uiParent != null)
            {
                currentVictoryUI.transform.SetParent(uiParent, false);
                // 如果设置了父节点，需要重置局部位置
                currentVictoryUI.transform.localPosition = Vector3.zero;
            }

            Debug.Log("生成平局结算UI 位置: (0,0,0)");
        }
        else
        {
            Debug.LogWarning("未设置平局UI预制体");
        }
    }

    /// <summary>
    /// 清除胜利结算UI
    /// </summary>
    void ClearVictoryUI()
    {
        if (currentVictoryUI != null)
        {
            Destroy(currentVictoryUI);
            currentVictoryUI = null;
        }
    }

    void PrintGridState()
    {
        string gridText = "当前网格状态:\n";
        for (int y = 2; y >= 0; y--)
        {
            for (int x = 0; x < 3; x++)
            {
                gridText += gridState[x, y] switch
                {
                    PlayerType.X => "X ",
                    PlayerType.O => "O ",
                    _ => "- "
                };
            }
            gridText += "\n";
        }
        Debug.Log(gridText);
    }

    public void ResetGame()
    {
        gameOver = false;
        currentWinner = PlayerType.None;
        needsWinCheck = false;
        InitializeGrid();

        // 清除显示对象
        foreach (GameObject obj in displayObjects)
        {
            if (obj != null) Destroy(obj);
        }
        displayObjects.Clear();

        // 清除胜利结算UI
        ClearVictoryUI();

        Debug.Log("游戏已重置");
    }

    Vector3 GetCellWorldPosition(int gridX, int gridY)
    {
        float posX = gridCenter.x + (gridX - 1) * cellSize;
        float posZ = gridCenter.z + (gridY - 1) * cellSize;
        return new Vector3(posX, gridCenter.y, posZ);
    }

    [ContextMenu("手动检查网格状态")]
    public void ManualCheckGridState()
    {
        CheckGridState();
        PrintGridState();
    }

    [ContextMenu("手动检查胜利条件")]
    public void ManualCheckWinCondition()
    {
        if (!gameOver) CheckWinCondition();
    }

    // 在OnDrawGizmos中添加调试显示
    void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        Gizmos.color = Color.cyan;
        for (int x = 0; x < 3; x++)
        {
            for (int y = 0; y < 3; y++)
            {
                Vector3 center = GetCellWorldPosition(x, y);
                Gizmos.DrawWireCube(center, new Vector3(cellSize, 0.1f, cellSize));

                // 显示当前格子状态
                if (Application.isPlaying)
                {
                    GUIStyle style = new GUIStyle();
                    style.normal.textColor = gridState[x, y] == PlayerType.X ? Color.red :
                                           gridState[x, y] == PlayerType.O ? Color.blue : Color.gray;
                    UnityEditor.Handles.Label(center + Vector3.up * 2,
                        $"{x},{y}\n{gridState[x, y]}", style);
                }
            }
        }
    }
}