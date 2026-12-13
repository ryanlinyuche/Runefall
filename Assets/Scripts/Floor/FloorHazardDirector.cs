using System.Collections.Generic;
using UnityEngine;

public class FloorHazardDirector : MonoBehaviour
{
    [SerializeField] private Transform floorRoot;
    [Tooltip("Used to sometimes target the tile the player is on. Found by 'Player' tag if empty.")]
    [SerializeField] private Transform player;

    [Header("Timing")]
    [Tooltip("Seconds of calm before the first tile falls.")]
    [SerializeField] private float startDelay = 5f;
    [Tooltip("Random seconds between collapses (min, max).")]
    [SerializeField] private Vector2 intervalRange = new Vector2(2.5f, 5f);

    [Header("Rules")]
    [Tooltip("Most tiles that can be warning/falling/down/rising at the same time.")]
    [SerializeField] private int maxTilesActive = 3;
    [Tooltip("Chance (0-1) that the chosen tile is the one under the player, to keep them moving.")]
    [Range(0f, 1f)]
    [SerializeField] private float targetPlayerChance = 0.3f;
    [SerializeField] private bool running = true;

    private readonly List<FallingTile> tiles = new List<FallingTile>();
    private float nextTime;

    public IReadOnlyList<FallingTile> Tiles => tiles;
    public bool Running { get => running; set => running = value; }

    private void Awake()
    {
        if (floorRoot == null)
        {
            Debug.LogError($"{nameof(FloorHazardDirector)}: no Floor Root assigned.", this);
            enabled = false;
            return;
        }

        foreach (Transform child in floorRoot)
        {
            if (child.GetComponent<Collider>() == null) continue;
            FallingTile tile = child.GetComponent<FallingTile>();
            if (tile == null) tile = child.gameObject.AddComponent<FallingTile>();
            tiles.Add(tile);
        }

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    private void OnEnable()
    {
        nextTime = Time.time + startDelay;
    }

    private void Update()
    {
        if (!running || Time.time < nextTime) return;
        nextTime = Time.time + Random.Range(intervalRange.x, intervalRange.y);

        int active = 0;
        foreach (FallingTile t in tiles)
            if (!t.IsIdle) active++;
        if (active >= maxTilesActive) return;

        FallingTile pick = null;
        if (player != null && Random.value < targetPlayerChance)
        {
            FallingTile under = TileUnder(player.position);
            if (under != null && under.IsIdle) pick = under;
        }
        if (pick == null) pick = RandomIdleTile();
        pick?.Trigger();
    }

    public bool TriggerTile(int index)
    {
        return index >= 0 && index < tiles.Count && tiles[index].Trigger();
    }

    private FallingTile RandomIdleTile()
    {
        int idleCount = 0;
        foreach (FallingTile t in tiles)
            if (t.IsIdle) idleCount++;
        if (idleCount == 0) return null;

        int n = Random.Range(0, idleCount);
        foreach (FallingTile t in tiles)
        {
            if (!t.IsIdle) continue;
            if (n-- == 0) return t;
        }
        return null;
    }

    private FallingTile TileUnder(Vector3 position)
    {
        if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<FallingTile>();
        }
        return null;
    }
}
