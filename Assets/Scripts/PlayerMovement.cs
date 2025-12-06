using System.Collections;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(Animator))]
public class GridPlayerMovement : MonoBehaviour
{
    [Header("Tilemaps")]
    public Grid grid;
    public Tilemap wallsTilemap;
    public Tilemap keyTilemap;
    public Tilemap chestTilemap;

    [Header("Movement")]
    public float stepTime = 0.12f;
    public bool preferHorizontal = true;

    [Header("Dash")]
    public float dashStepTime = 0.06f;
    public float dashCooldown = 2f;
    public int dashDistance = 2;

    [Header("Death")]
    public float deathRestartDelay = 0.25f;

    private Vector3Int playerCell;
    private bool moving;
    private Vector3Int lastMoveDirection = Vector3Int.right;
    private bool canDash = true;
    private float dashCooldownTimer;
    private bool dead;
    private bool gameWon;

    private Animator animator;

    public bool IsMoving => moving;
    public bool HasWon => gameWon;

    void Awake()
    {
        if (!grid || !wallsTilemap || !keyTilemap)
        {
            Debug.LogError("GridPlayerMovement: Missing references.");
            enabled = false;
            return;
        }

        animator = GetComponent<Animator>();

        playerCell = grid.WorldToCell(transform.position);
        transform.position = grid.GetCellCenterWorld(playerCell);
    }

    void Update()
    {
        if (dead || gameWon) return;

        if (!canDash)
        {
            dashCooldownTimer -= Time.unscaledDeltaTime;
            if (dashCooldownTimer <= 0f)
                canDash = true;
        }

        if (moving) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        // Input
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

        // Dash with last direction if Shift pressed without moving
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

        // Flip sprite
        if (dir.x > 0) transform.localScale = Vector3.one;
        else if (dir.x < 0) transform.localScale = new Vector3(-1, 1, 1);

        // Update animator
        if (animator != null)
            animator.SetBool("isRunning", true);
    }

    IEnumerator TryDash(Vector3Int dir)
    {
        Vector3Int checkPos = playerCell;
        int actualDistance = 0;

        for (int i = 1; i <= dashDistance; i++)
        {
            checkPos = playerCell + (dir * i);
            if (IsBlocked(checkPos) || HasBox(checkPos)) break;
            actualDistance = i;
        }

        if (actualDistance == 0)
        {
            yield return TrySlide(dir);
            yield break;
        }

        canDash = false;
        dashCooldownTimer = dashCooldown;

        Vector3 startPos = transform.position;
        Vector3Int targetCell = playerCell + dir * actualDistance;
        Vector3 endPos = grid.GetCellCenterWorld(targetCell);

        moving = true;
        float t = 0f;
        float dashTime = Mathf.Max(0.0001f, dashStepTime * actualDistance);

        while (t < 1f)
        {
            t += Time.deltaTime / dashTime;
            transform.position = Vector3.Lerp(startPos, endPos, EaseOutCubic(t));
            yield return null;
        }

        transform.position = endPos;
        playerCell = targetCell;
        moving = false;

        CheckWin();
    }

    IEnumerator TrySlide(Vector3Int dir)
    {
        Vector3Int nextCell = playerCell + dir;

        if (IsBlocked(nextCell)) yield break;

        bool pushing = HasBox(nextCell);
        Vector3Int boxFrom = nextCell;
        Vector3Int boxTo = nextCell + dir;

        if (pushing)
        {
            if (HasBox(boxTo) || IsBlocked(boxTo)) yield break;
        }

        Vector3 startPos = transform.position;
        Vector3 endPos = grid.GetCellCenterWorld(nextCell);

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
            t += Time.deltaTime / stepTime;
            float u = Mathf.Clamp01(t);

            transform.position = Vector3.Lerp(startPos, endPos, u);

            if (pushing)
            {
                Vector3 offset = Vector3.Lerp(Vector3.zero, boxDelta, u);
                keyTilemap.SetTransformMatrix(boxFrom, Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one));
            }

            yield return null;
        }

        transform.position = endPos;
        playerCell = nextCell;

        if (pushing)
        {
            keyTilemap.SetTransformMatrix(boxFrom, Matrix4x4.identity);
            keyTilemap.SetTile(boxTo, boxTile);
            keyTilemap.SetTile(boxFrom, null);
            keyTilemap.RefreshAllTiles();
        }

        moving = false;

        CheckWin();
    }

    float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

    bool IsBlocked(Vector3Int cell) => wallsTilemap.HasTile(cell);

    bool HasBox(Vector3Int cell) => keyTilemap.HasTile(cell);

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
        yield return new WaitForSecondsRealtime(deathRestartDelay);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void CheckWin()
    {
        if (gameWon || chestTilemap == null) return;

        foreach (Vector3Int pos in chestTilemap.cellBounds.allPositionsWithin)
        {
            if (!chestTilemap.HasTile(pos)) continue;
            if (!keyTilemap.HasTile(pos)) return; // chest not covered by key
        }

        gameWon = true;
        Time.timeScale = 0f;
    }
}
