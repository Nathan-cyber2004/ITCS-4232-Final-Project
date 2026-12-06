using System.Collections.Generic;
using UnityEngine;

public class SpawnManager : MonoBehaviour
{
    [SerializeField] private GenerateDungeon dungeonGenerator;
    [SerializeField] private EnemyController enemyPrefab;
    [SerializeField] private GameObject coinPrefab;
    [SerializeField] private Weapon[] weaponOptions;
    [SerializeField] private PlayerMovement player;
    [SerializeField] private GameManager gameManager;
    [SerializeField, Min(0)] private int baseEnemiesPerRoom = 2;
    [SerializeField, Min(0)] private int additionalEnemiesPerDifficultyLevel = 1;
    [SerializeField, Min(1)] private int difficultyLevel = 1;
    [SerializeField, Min(1)] private int maximumEnemiesPerRoom = 20;
    [SerializeField, Min(0f)] private float spawnInset = 2f;
    [SerializeField, Range(0f, 1f)] private float coinDropChance = 0.5f;
    [SerializeField, Range(0f, 1f)] private float weaponDropChance = 0.5f;
    [SerializeField, Min(0f)] private float coinScatterRadius = 0.35f;
    [SerializeField, Min(0f)] private float playerSafeDistance = 4f;
    [SerializeField, Min(0.1f)] private float spawnClearanceRadius = 0.8f;
    [SerializeField, Min(1)] private int spawnPositionAttempts = 40;

    private readonly List<EnemyController> activeEnemies = new List<EnemyController>();
    private readonly List<Weapon> availableWeapons = new List<Weapon>();
    private bool[] completedRooms;
    private int activeRoomIndex = -1;
    private bool initialized;

    public int DifficultyLevel => difficultyLevel;

    private void Start()
    {
        if (dungeonGenerator == null)
        {
            dungeonGenerator = FindFirstObjectByType<GenerateDungeon>();
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
        }

        if (gameManager == null)
        {
            gameManager = FindFirstObjectByType<GameManager>();
        }

        if (dungeonGenerator == null)
        {
            Debug.LogError("SpawnManager requires a GenerateDungeon component.", this);
            enabled = false;
            return;
        }

        if (enemyPrefab == null)
        {
            Debug.LogError("Assign an enemy prefab to SpawnManager.", this);
            enabled = false;
            return;
        }

        if (player == null)
        {
            Debug.LogError("SpawnManager could not find a PlayerMovement component.", this);
            enabled = false;
            return;
        }

        if (gameManager == null)
        {
            Debug.LogError("SpawnManager requires a GameManager.", this);
            enabled = false;
            return;
        }

        if (coinPrefab == null)
        {
            Debug.LogError("Assign a coin prefab to SpawnManager; enemy coin drops will be unavailable.", this);
        }

        if (weaponOptions != null)
        {
            foreach (Weapon weapon in weaponOptions)
            {
                if (weapon == null)
                {
                    Debug.LogError("SpawnManager weapon options cannot contain null entries.", this);
                    continue;
                }

                Weapon weaponTemplate = Instantiate(weapon);
                weaponTemplate.gameObject.SetActive(false);
                availableWeapons.Add(weaponTemplate);
            }
        }

        if (availableWeapons.Count == 0)
        {
            Debug.LogError("Assign at least one weapon option to SpawnManager.", this);
            enabled = false;
            return;
        }

        if (dungeonGenerator.IsGenerated)
        {
            InitializeRooms();
        }
        else
        {
            dungeonGenerator.DungeonGenerated += OnDungeonGenerated;
        }
    }

    private void OnDestroy()
    {
        if (dungeonGenerator != null)
        {
            dungeonGenerator.DungeonGenerated -= OnDungeonGenerated;
        }

        foreach (EnemyController enemy in activeEnemies)
        {
            if (enemy != null)
            {
                enemy.Died -= OnEnemyDied;
            }
        }
    }

    private void Update()
    {
        if (!initialized || player == null)
        {
            return;
        }

        if (activeRoomIndex >= 0)
        {
            activeEnemies.RemoveAll(enemy => enemy == null || enemy.IsDead);
            if (activeEnemies.Count == 0)
            {
                CompleteActiveRoom();
            }

            return;
        }

        int roomIndex = GetRoomAtPosition(player.transform.position);
        if (roomIndex >= 0 && !completedRooms[roomIndex])
        {
            StartRoomEncounter(roomIndex);
        }
    }

    public void SetDifficultyLevel(int level)
    {
        if (level < 1)
        {
            Debug.LogError("Difficulty level must be at least one.", this);
            return;
        }

        if (difficultyLevel == level)
        {
            return;
        }

        difficultyLevel = level;
        activeEnemies.RemoveAll(enemy => enemy == null || enemy.IsDead);
        foreach (EnemyController enemy in activeEnemies)
        {
            enemy.SetDifficultyLevel(difficultyLevel);
        }

        if (activeRoomIndex >= 0)
        {
            int additionalEnemyCount = GetEnemyCountForCurrentDifficulty() - activeEnemies.Count;
            if (additionalEnemyCount > 0)
            {
                SpawnEnemies(activeRoomIndex, additionalEnemyCount);
            }
        }
    }

    private void OnDungeonGenerated(GenerateDungeon generator)
    {
        if (generator == dungeonGenerator)
        {
            InitializeRooms();
        }
    }

    private void InitializeRooms()
    {
        if (dungeonGenerator.Rooms.Count == 0)
        {
            Debug.LogError("SpawnManager cannot start because the dungeon has no rooms.", this);
            return;
        }

        completedRooms = new bool[dungeonGenerator.Rooms.Count];
        activeEnemies.Clear();
        activeRoomIndex = -1;
        initialized = true;
    }

    private int GetRoomAtPosition(Vector2 position)
    {
        for (int i = 0; i < dungeonGenerator.Rooms.Count; i++)
        {
            if (dungeonGenerator.Rooms[i].Bounds.Contains(position))
            {
                return i;
            }
        }

        return -1;
    }

    private void StartRoomEncounter(int roomIndex)
    {
        activeRoomIndex = roomIndex;
        dungeonGenerator.SetRoomDoorwaysBlocked(roomIndex, true);

        SpawnEnemies(roomIndex, GetEnemyCountForCurrentDifficulty());
    }

    private int GetEnemyCountForCurrentDifficulty()
    {
        return Mathf.Clamp(
            baseEnemiesPerRoom + (difficultyLevel - 1) * additionalEnemiesPerDifficultyLevel,
            0,
            maximumEnemiesPerRoom);
    }

    private void SpawnEnemies(int roomIndex, int enemyCount)
    {
        GenerateDungeon.RoomInfo room = dungeonGenerator.Rooms[roomIndex];
        for (int i = 0; i < enemyCount; i++)
        {
            Vector2 spawnPosition = FindSpawnPosition(room);
            EnemyController enemy = Instantiate(enemyPrefab, spawnPosition, Quaternion.identity);
            enemy.SetDifficultyLevel(difficultyLevel);
            Weapon enemyWeapon = availableWeapons[Random.Range(0, availableWeapons.Count)];
            enemy.SetWeapon(enemyWeapon);
            enemy.Died += OnEnemyDied;
            activeEnemies.Add(enemy);
        }
    }

    private void OnEnemyDied(EnemyController enemy)
    {
        enemy.Died -= OnEnemyDied;
        gameManager.RegisterEnemyKill(enemy);
        Vector2 deathPosition = enemy.transform.position;
        DropEnemyWeapon(enemy, deathPosition);

        if (coinPrefab == null || coinDropChance <= 0f || Random.value > coinDropChance)
        {
            return;
        }

        int coinCount = Random.Range(1, 4);
        for (int i = 0; i < coinCount; i++)
        {
            Vector2 scatter = Random.insideUnitCircle * coinScatterRadius;
            Instantiate(coinPrefab, deathPosition + scatter, Quaternion.identity);
        }
    }

    private void DropEnemyWeapon(EnemyController enemy, Vector2 deathPosition)
    {
        Weapon weapon = enemy.EquippedWeapon;
        if (weapon == null || weaponDropChance <= 0f || Random.value >= weaponDropChance)
        {
            return;
        }

        Vector2 scatter = Random.insideUnitCircle * coinScatterRadius;
        Weapon droppedWeapon = Instantiate(weapon, deathPosition + scatter, Quaternion.identity);
        droppedWeapon.gameObject.SetActive(true);
        WeaponDropLifetime lifetime = droppedWeapon.gameObject.AddComponent<WeaponDropLifetime>();
        lifetime.Initialize(Camera.main);
    }

    private Vector2 FindSpawnPosition(GenerateDungeon.RoomInfo room)
    {
        Rect bounds = room.Bounds;
        float insetX = Mathf.Min(spawnInset, bounds.width * 0.25f);
        float insetY = Mathf.Min(spawnInset, bounds.height * 0.25f);
        float minX = bounds.xMin + insetX;
        float maxX = bounds.xMax - insetX;
        float minY = bounds.yMin + insetY;
        float maxY = bounds.yMax - insetY;
        Vector2 bestPosition = room.Center;
        float bestPlayerDistance = -1f;

        for (int i = 0; i < spawnPositionAttempts; i++)
        {
            Vector2 candidate = new Vector2(
                Random.Range(minX, maxX),
                Random.Range(minY, maxY));
            float distanceFromPlayer = Vector2.Distance(candidate, player.transform.position);
            bool hasClearance = HasSpawnClearance(candidate);
            if (hasClearance && distanceFromPlayer > bestPlayerDistance)
            {
                bestPosition = candidate;
                bestPlayerDistance = distanceFromPlayer;
            }

            if (hasClearance && distanceFromPlayer >= playerSafeDistance)
            {
                return candidate;
            }
        }

        if (bestPlayerDistance < playerSafeDistance)
        {
            Debug.LogWarning(
                "No enemy spawn point met the clearance and player-distance settings; using the best available point.",
                this);
        }

        return bestPosition;
    }

    private bool HasSpawnClearance(Vector2 candidate)
    {
        if (Physics2D.OverlapCircle(candidate, spawnClearanceRadius) != null)
        {
            return false;
        }

        float minimumEnemySpacing = spawnClearanceRadius * 2f;
        foreach (EnemyController enemy in activeEnemies)
        {
            if (enemy != null
                && Vector2.Distance(candidate, enemy.transform.position) < minimumEnemySpacing)
            {
                return false;
            }
        }

        return true;
    }

    private void CompleteActiveRoom()
    {
        dungeonGenerator.SetRoomDoorwaysBlocked(activeRoomIndex, false);
        completedRooms[activeRoomIndex] = true;
        activeRoomIndex = -1;
    }
}
