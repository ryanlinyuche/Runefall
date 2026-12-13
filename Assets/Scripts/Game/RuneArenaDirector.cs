using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RuneArenaDirector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private EnemyFollow enemyPrefab;
    [Tooltip("Optional long-range caster, spawned alongside the melee enemies.")]
    [SerializeField] private RangedEnemy rangedEnemyPrefab;
    [Tooltip("Optional floating spell caster. If empty, loads 'Mage' from a Resources folder.")]
    [SerializeField] private MageEnemy magePrefab;
    [SerializeField] private FirstPersonController player;
    [SerializeField] private FloorHazardDirector hazards;
    [Tooltip("Plays its 'goes to 11' overload before the floor collapses. Found automatically if empty.")]
    [SerializeField] private DifficultyMeter difficultyMeter;

    [Header("Enemies")]
    [SerializeField] private int topGoblins = 4;
    [SerializeField] private int topRockDudes = 0;
    [SerializeField] private int topMages = 0;
    [Tooltip("Distance from the player the enemies appear at.")]
    [SerializeField] private float spawnRadius = 12f;
    [Tooltip("Height above the ground for the enemy's pivot (half the capsule height + a little).")]
    [SerializeField] private float spawnHeightOffset = 1.1f;
    [Tooltip("Seconds after the scene starts before the enemies appear.")]
    [SerializeField] private float spawnDelay = 0.5f;

    [Header("Collapse")]
    [Tooltip("Pause after the last enemy dies before the meter overloads.")]
    [SerializeField] private float collapseDelay = 1.5f;
    [Tooltip("Shake time before the tiles drop.")]
    [SerializeField] private float collapseWarning = 1.2f;
    [Tooltip("Random extra delay per tile so they don't all drop on the same frame.")]
    [SerializeField] private float collapseStagger = 0.5f;

    [Header("Grass arena")]
    [Tooltip("Where the player respawns once they're in the grass arena.")]
    [SerializeField] private Transform grassSpawnPoint;
    [Tooltip("Player kill height while in the grass arena (below the grass ground).")]
    [SerializeField] private float grassKillHeight = -140f;

    [Header("Staff")]
    [Tooltip("Starts hidden; appears on the grass in front of the falling player.")]
    [SerializeField] private StaffPickup staffPickup;
    [Tooltip("How far in front of the player's landing spot the staff and the greatsword appear (side by side).")]
    [SerializeField] private float weaponsAhead = 12f;
    [Tooltip("Gap between the staff and the greatsword.")]
    [SerializeField] private float weaponsGap = 5f;
    [Tooltip("The staff follows the player's fall until they're this high above the grass, then stays put.")]
    [SerializeField] private float staffLockHeight = 25f;
    [Tooltip("Keeps the staff on the grass: max distance from the grass arena centre.")]
    [SerializeField] private float grassRadius = 60f;

    private readonly List<MonoBehaviour> alive = new List<MonoBehaviour>();
    private bool collapsed;

    public int EnemiesAlive => alive.Count;
    public bool Collapsed => collapsed;

    private void Awake()
    {
        if (player == null) player = FindAnyObjectByType<FirstPersonController>();
        if (hazards == null) hazards = FindAnyObjectByType<FloorHazardDirector>();
        GameObject rocks = GameObject.Find("Rocks");
        if (rocks != null) rocks.SetActive(false);
        if (difficultyMeter == null) difficultyMeter = FindAnyObjectByType<DifficultyMeter>();
        if (magePrefab == null) magePrefab = Resources.Load<MageEnemy>("Mage");
        if (hazards != null) hazards.Running = false;

        if (FindAnyObjectByType<RuneStone>() == null)
        {
            GameObject stones = Resources.Load<GameObject>("RuneStones");
            if (stones != null) Instantiate(stones).name = stones.name;
        }
    }

    private IEnumerator Start()
    {
        if (enemyPrefab == null || player == null)
        {
            Debug.LogError($"{nameof(RuneArenaDirector)}: assign Enemy Prefab and Player.", this);
            yield break;
        }

        if (spawnDelay > 0f) yield return new WaitForSeconds(spawnDelay);
        while (!GameFlow.ReadyForEnemies) yield return null;
        SpawnEnemies();
    }

    private void SpawnEnemies()
    {
        Vector3 center = player.transform.position;
        float startAngle = Random.Range(0f, 360f);
        RuneStone anyStone = FindAnyObjectByType<RuneStone>();
        if (rangedEnemyPrefab == null && anyStone != null) rangedEnemyPrefab = anyStone.RockDudePrefab;
        if (magePrefab == null && anyStone != null) magePrefab = anyStone.MagePrefab;
        int ranged = rangedEnemyPrefab != null ? Mathf.Max(0, topRockDudes) : 0;
        int mages = magePrefab != null ? Mathf.Max(0, topMages) : 0;
        int total = topGoblins + ranged + mages;

        var kinds = new int[total];
        var specials = new List<int>();
        for (int k = 0; k < ranged; k++) specials.Add(1);
        for (int k = 0; k < mages; k++) specials.Add(2);
        for (int k = 0; k < specials.Count; k++)
        {
            int slot = Mathf.Min(total - 1, (k + 1) * total / (specials.Count + 1));
            while (kinds[slot] != 0) slot = (slot + 1) % total;
            kinds[slot] = specials[k];
        }
        int rangedPlaced = 0, magePlaced = 0, meleePlaced = 0;

        for (int i = 0; i < total; i++)
        {
            float angle = (startAngle + 360f * i / total) * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnRadius;

            if (Physics.Raycast(new Vector3(pos.x, center.y + 20f, pos.z), Vector3.down, out RaycastHit hit, 60f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + spawnHeightOffset;
            else
                pos.y = center.y + spawnHeightOffset;

            Vector3 toPlayer = center - pos;
            toPlayer.y = 0f;
            Quaternion rot = toPlayer.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

            if (kinds[i] == 2)
            {
                MageEnemy mage = Instantiate(magePrefab, pos + Vector3.up * 0.6f, rot);
                mage.name = $"{magePrefab.name} {++magePlaced}";
                mage.Died += e => OnEnemyDied(e);
                alive.Add(mage);
            }
            else if (kinds[i] == 1)
            {
                RangedEnemy caster = Instantiate(rangedEnemyPrefab, pos, rot);
                caster.name = $"{rangedEnemyPrefab.name} {++rangedPlaced}";
                caster.Died += e => OnEnemyDied(e);
                alive.Add(caster);
            }
            else
            {
                EnemyFollow enemy = Instantiate(enemyPrefab, pos, rot);
                enemy.name = $"{enemyPrefab.name} {++meleePlaced}";
                enemy.Died += e => OnEnemyDied(e);
                alive.Add(enemy);
            }
        }
    }

    private void OnEnemyDied(MonoBehaviour enemy)
    {
        alive.Remove(enemy);
        if (alive.Count == 0 && !collapsed)
            StartCoroutine(CollapseFloor());
    }

    private IEnumerator CollapseFloor()
    {
        collapsed = true;
        if (hazards != null) hazards.Running = false;
        yield return new WaitForSeconds(collapseDelay);

        if (difficultyMeter != null) yield return difficultyMeter.Overload();

        Sfx.Play("floor_collapse", 1f, 0.7f, 0f);
        if (player != null)
        {
            player.KillHeight = grassKillHeight;
            if (grassSpawnPoint != null) player.RespawnPoint = grassSpawnPoint;
        }

        if (hazards != null)
        {
            hazards.Running = false;
            foreach (FallingTile tile in hazards.Tiles)
                tile.Collapse(collapseWarning + Random.Range(0f, collapseStagger));
        }

        if (staffPickup != null && player != null)
            StartCoroutine(PlaceStaffDuringFall());
        if (player != null)
            StartCoroutine(WakeFirstStoneOnLanding());
    }

    private IEnumerator WakeFirstStoneOnLanding()
    {
        float grassY = grassSpawnPoint != null ? grassSpawnPoint.position.y : grassKillHeight + 40f;
        Transform p = player.transform;
        while (!(p.position.y < grassY + 6f && player.IsGrounded)) yield return null;
        yield return new WaitForSeconds(0.4f);

        RuneStone first = null;
        foreach (RuneStone s in FindObjectsByType<RuneStone>())
            if (s.StartsOnLanding) { first = s; break; }
        if (first == null)
        {
            float best = float.MaxValue;
            foreach (RuneStone s in FindObjectsByType<RuneStone>())
            {
                float d = (s.transform.position - p.position).sqrMagnitude;
                if (d < best) { best = d; first = s; }
            }
        }
        if (first != null) first.Awaken();

        yield return new WaitForSeconds(3.5f);
        var staff = player.GetComponent<PlayerStaff>();
        if (staff != null && !(staff.HasStaff && staff.HasSword))
            RuneStoneProgress.Instance.Banner("Grab your weapons!\nThe staff and the greatsword are just ahead", 4.5f);
    }

    private IEnumerator PlaceStaffDuringFall()
    {
        float grassY = grassSpawnPoint != null ? grassSpawnPoint.position.y : grassKillHeight + 40f;
        Vector3 centre = grassSpawnPoint != null ? grassSpawnPoint.position : new Vector3(0f, grassY, 0f);

        staffPickup.gameObject.SetActive(true);
        Transform p = player.transform;

        Vector3 flatForward = Vector3.forward;
        while (p.position.y - grassY > staffLockHeight)
        {
            flatForward = new Vector3(p.forward.x, 0f, p.forward.z);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, flatForward);
            Vector3 spot = WeaponSpot(new Vector3(p.position.x, grassY, p.position.z) + flatForward * weaponsAhead + right * (weaponsGap * 0.5f), centre, grassY);
            staffPickup.PlaceAt(spot, Quaternion.LookRotation(-flatForward));
            yield return null;
        }
        Vector3 landing = new Vector3(p.position.x, grassY, p.position.z);
        Vector3 side = Vector3.Cross(Vector3.up, flatForward) * (weaponsGap * 0.5f);
        Vector3 ahead = landing + flatForward * weaponsAhead;
        staffPickup.PlaceAt(GroundAt(WeaponSpot(ahead + side, centre, grassY), grassY), Quaternion.LookRotation(-flatForward));
        SwordPickup.Create(GroundAt(WeaponSpot(ahead - side, centre, grassY), grassY));
    }

    private Vector3 WeaponSpot(Vector3 spot, Vector3 centre, float grassY)
    {
        Vector3 fromCentre = spot - centre;
        fromCentre.y = 0f;
        if (fromCentre.magnitude > grassRadius) spot = centre + fromCentre.normalized * grassRadius;
        spot.y = grassY - 0.1f;
        return spot;
    }

    private static Vector3 GroundAt(Vector3 spot, float grassY)
    {
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(spot.x, grassY + 30f, spot.z), Vector3.down, 60f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<RuneStone>() != null) continue;
            if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (Mathf.Abs(hit.point.y - grassY) > 6f) continue;
            best = Mathf.Max(best, hit.point.y);
        }
        if (!float.IsNegativeInfinity(best)) spot.y = best;
        return spot;
    }

    private void OnDrawGizmosSelected()
    {
        if (player == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(player.transform.position, spawnRadius);
    }
}
