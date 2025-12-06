
using System.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

public class EnemyController : MonoBehaviour
{
    public Grid grid;
    public Tilemap wallTilemap;
    public float moveDelay = 0.8f;

    private Vector3Int enemyCell;

    void Start()
    {
        enemyCell = grid.WorldToCell(transform.position);
        transform.position = grid.GetCellCenterWorld(enemyCell);
        StartCoroutine(MoveRoutine());
    }

    IEnumerator MoveRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(moveDelay);

            Vector3Int dir = RandomDirection();
            Vector3Int target = enemyCell + dir;

            if (wallTilemap.HasTile(target))
                continue;

            enemyCell = target;
            transform.position = grid.GetCellCenterWorld(enemyCell);
        }
    }

    Vector3Int RandomDirection()
    {
        int r = Random.Range(0, 4);
        if (r == 0) return Vector3Int.up;
        if (r == 1) return Vector3Int.down;
        if (r == 2) return Vector3Int.left;
        return Vector3Int.right;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
            player.KillPlayer();
    }
}
