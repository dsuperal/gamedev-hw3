using System.Collections;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public class PlayerController : MonoBehaviour
{
    public Grid grid;
    public Tilemap wallTilemap;
    public Tilemap keyTilemap;
    public Tilemap chestTilemap;
    public float stepTime = 0.12f;

    private Vector3Int playerCell;
    private bool moving;

    void Start()
    {
        playerCell = grid.WorldToCell(transform.position);
        transform.position = grid.GetCellCenterWorld(playerCell);
    }

    void Update()
    {
        if (moving) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        Vector3Int dir = Vector3Int.zero;

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
            dir = Vector3Int.up;
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
            dir = Vector3Int.down;
        else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            dir = Vector3Int.left;
        else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            dir = Vector3Int.right;

        if (dir == Vector3Int.zero) return;

        StartCoroutine(Move(dir));
    }

    IEnumerator Move(Vector3Int dir)
    {
        Vector3Int target = playerCell + dir;

        if (wallTilemap.HasTile(target))
            yield break;

        if (keyTilemap.HasTile(target))
        {
            Vector3Int keyTarget = target + dir;

            if (wallTilemap.HasTile(keyTarget)) yield break;
            if (keyTilemap.HasTile(keyTarget)) yield break;

            TileBase key = keyTilemap.GetTile(target);
            keyTilemap.SetTile(target, null);
            keyTilemap.SetTile(keyTarget, key);
        }

        yield return StartCoroutine(SmoothMove(target));

        if (AreAllChestsFilled())
            Debug.Log("YOU WIN!");
    }

    IEnumerator SmoothMove(Vector3Int target)
    {
        moving = true;

        Vector3 start = transform.position;
        Vector3 end = grid.GetCellCenterWorld(target);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / stepTime;
            transform.position = Vector3.Lerp(start, end, t);
            yield return null;
        }

        transform.position = end;
        playerCell = target;
        moving = false;
    }

    bool AreAllChestsFilled()
    {
        foreach (Vector3Int pos in chestTilemap.cellBounds.allPositionsWithin)
        {
            if (!chestTilemap.HasTile(pos)) continue;
            if (!keyTilemap.HasTile(pos)) return false;
        }
        return true;
    }

    public void KillPlayer()
    {
        Debug.Log("PLAYER DIED");
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
