using System.Collections;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public class playerController : MonoBehaviour
{
    [Header("Tilemaps")]
    [SerializeField] Grid grid;
    [SerializeField] Tilemap wallsTilemap;
    [SerializeField] Tilemap keyTilemap;
    [SerializeField] Tilemap chestTilemap;

    [Header("Movement")]
    [SerializeField] float stepTime = 0.12f;
    [SerializeField] bool preferHorizontal = true;

    [Header("Dash")]
    [SerializeField] float dashStepTime = 0.06f;
    [SerializeField] float dashCooldown = 2f;
    [SerializeField] int dashDistance = 2;

    [Header("Win UI")]
    [SerializeField] GameObject winPanel;        // 
    [SerializeField] float winShowDelay = 0.12f; // 

    [Header("Death")]
    [SerializeField] float deathRestartDelay = 0.25f;

    Vector3Int playerCell;
    bool moving;
    Vector3Int lastMoveDirection = Vector3Int.right;
    bool canDash = true;
    float dashCooldownTimer;
    bool dead;
    bool gameWon;

    void Awake()
    {
        if (!grid || !wallsTilemap || !keyTilemap)
        {
            Debug.LogError("playerController: Missing required references. Disabling.");
            enabled = false;
            return;
        }

        // initial snap to grid
        playerCell = grid.WorldToCell(transform.position);
        transform.position = grid.GetCellCenterWorld(playerCell);

        if (winPanel != null)
            winPanel.SetActive(false);
    }

    void Update()
    {
        if (dead || gameWon) return;

        if (!canDash)
        {
            dashCooldownTimer -= Time.unscaledDeltaTime; // 
            if (dashCooldownTimer <= 0f)
                canDash = true;
        }

        if (moving) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        bool shiftPressed = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

        int x = 0, y = 0;
        if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) x = 1;
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) x = -1;

        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) y = 1;
        else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) y = -1;

        if (x != 0 && y != 0)
        {
            if (preferHorizontal) y = 0;
            else x = 0;
        }

        if (shiftPressed && x == 0 && y == 0 &&
            (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
        {
            x = lastMoveDirection.x;
            y = lastMoveDirection.y;
        }

        if (x == 0 && y == 0) return;

        Vector3Int dir = new Vector3Int(x, y, 0);
        lastMoveDirection = dir;

        if (shiftPressed && canDash)
            StartCoroutine(TryDash(dir));
        else
            StartCoroutine(TrySlide(dir));
    }

    // ---------------- DASH ----------------
    IEnumerator TryDash(Vector3Int dir)
    {
        Vector3Int checkPos = playerCell;
        int actualDashDistance = 0;

        for (int i = 1; i <= dashDistance; i++)
        {
            checkPos = playerCell + (dir * i);

            if (IsBlockedForPlayer(checkPos)) break;
            if (HasBox(checkPos)) break;

            actualDashDistance = i;
        }

        if (actualDashDistance == 0)
        {
            yield return TrySlide(dir);
            yield break;
        }

        canDash = false;
        dashCooldownTimer = dashCooldown;

        Vector3 startPos = transform.position;
        Vector3Int targetCell = playerCell + (dir * actualDashDistance);
        Vector3 endPos = grid.GetCellCenterWorld(targetCell);

        moving = true;
        float t = 0f;
        float dashTime = Mathf.Max(0.0001f, dashStepTime * actualDashDistance);

        while (t < 1f)
        {
            t += Time.deltaTime / dashTime;
            transform.position = Vector3.Lerp(startPos, endPos, EaseOutCubic(Mathf.Clamp01(t)));
            yield return null;
        }

        transform.position = endPos;
        playerCell = targetCell;
        moving = false;

        CheckWinCondition();
    }

    // ---------------- SLIDE / PUSH ----------------
    IEnumerator TrySlide(Vector3Int dir)
    {
        Vector3Int next = playerCell + dir;

        if (IsBlockedForPlayer(next))
            yield break;

        bool pushing = HasBox(next);
        Vector3Int boxFrom = next;
        Vector3Int boxTo = next + dir;

        if (pushing)
        {
            if (HasBox(boxTo)) yield break;
            if (IsBlockedForBox(boxTo)) yield break;
        }

        Vector3 playerStart = transform.position;
        Vector3 playerEnd = grid.GetCellCenterWorld(next);

        TileBase boxTile = null;
        Vector3 boxDelta = Vector3.zero;

        if (pushing)
        {
            boxTile = keyTilemap.GetTile(boxFrom);
            Vector3 boxStart = grid.GetCellCenterWorld(boxFrom);
            Vector3 boxEnd = grid.GetCellCenterWorld(boxTo);
            boxDelta = boxEnd - boxStart;
        }

        moving = true;
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.0001f, stepTime);
            float u = Mathf.Clamp01(t);

            transform.position = Vector3.Lerp(playerStart, playerEnd, u);

            if (pushing)
            {
                Vector3 offset = Vector3.Lerp(Vector3.zero, boxDelta, u);
                keyTilemap.SetTransformMatrix(boxFrom, Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one));
            }

            yield return null;
        }

        transform.position = playerEnd;
        playerCell = next;

        if (pushing)
        {
            keyTilemap.SetTransformMatrix(boxFrom, Matrix4x4.identity);
            keyTilemap.SetTile(boxTo, boxTile);
            keyTilemap.SetTile(boxFrom, null);
            keyTilemap.RefreshAllTiles();
        }

        moving = false;

        CheckWinCondition();
    }

    float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

    // ---------------- BLOCK CHECKS ----------------
    bool IsBlockedForPlayer(Vector3Int c)
    {
        if (wallsTilemap.HasTile(c)) return true;
        
        return false;
    }

    bool IsBlockedForBox(Vector3Int c)
    {
        if (wallsTilemap.HasTile(c)) return true;
        return false;
    }

    bool HasBox(Vector3Int c) => keyTilemap.HasTile(c);

    //
    void OnTriggerEnter2D(Collider2D other)
    {
        if (dead || gameWon) return;

        EnemyChaser enemy = other.GetComponent<EnemyChaser>();
        if (enemy != null)
        {
            Die();
        }
    }

    void Die()
    {
        if (dead) return;
        dead = true;
        StartCoroutine(RestartLevel());
    }

    IEnumerator RestartLevel()
    {
        yield return new WaitForSecondsRealtime(deathRestartDelay); // use realtime so restart occurs even if timeScale changed
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---------------- WIN CONDITION ----------------
    void CheckWinCondition()
    {
        if (gameWon) return;

        if (chestTilemap == null)
            return; // no chests to check

        // iterate the bounds — only accept positions that have a chest tile
        foreach (Vector3Int pos in chestTilemap.cellBounds.allPositionsWithin)
        {
            if (!chestTilemap.HasTile(pos)) continue;
            if (!keyTilemap.HasTile(pos)) return; // chest without key -> not yet won
        }

        // all chests that exist have keys on top
        StartCoroutine(WinRoutine());
    }

    IEnumerator WinRoutine()
    {
        gameWon = true;

        // small delay for finishing animation / smoothing
        yield return new WaitForSecondsRealtime(winShowDelay);

        if (winPanel != null)
            winPanel.SetActive(true);

        // freeze the gameplay
        Time.timeScale = 0f;
    }

    
    public bool IsMoving => moving;
    public bool HasWon => gameWon;
}
