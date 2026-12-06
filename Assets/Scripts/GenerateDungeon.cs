using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class GenerateDungeon : MonoBehaviour
{
    public struct DoorwayInfo
    {
        public Vector2 LocalPosition;
        public Vector2 LocalSize;
    }

    public struct RoomInfo
    {
        public Rect Bounds;
        public Vector2 Center;
        public DoorwayInfo[] Doorways;
    }

    [SerializeField] private int mapWidth = 145;
    [SerializeField] private int mapHeight = 105;
    [SerializeField] private int roomCount = 12;
    [SerializeField] private Vector2Int minRoomSize = new Vector2Int(16, 12);
    [SerializeField] private Vector2Int maxRoomSize = new Vector2Int(24, 16);
    [SerializeField] private int corridorWidth = 3;
    [SerializeField] private float cellSize = 1f;
    [SerializeField] private int seed;
    [SerializeField] private Transform player;
    [SerializeField] private Color roomColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private Color corridorColor = new Color(0.75f, 0.3f, 0.3f, 0.7f);
    [SerializeField] private Color wallColor = Color.black;

    private enum CellType
    {
        Wall,
        Room,
        Corridor
    }

    private struct Room
    {
        public int x;
        public int y;
        public int width;
        public int height;

        public Vector2Int Center => new Vector2Int(x + width / 2, y + height / 2);

        public bool Contains(int cellX, int cellY)
        {
            return cellX >= x && cellX < x + width
                && cellY >= y && cellY < y + height;
        }

        public bool Overlaps(Room other, int padding)
        {
            return x < other.x + other.width + padding
                && x + width + padding > other.x
                && y < other.y + other.height + padding
                && y + height + padding > other.y;
        }
    }

    private struct Doorway
    {
        public Vector2Int Cell;
        public bool IsVerticalBarrier;
    }

    private Sprite squareSprite;
    private const float TileRenderOverlap = 1.02f;
    private readonly List<RoomInfo> roomInfos = new List<RoomInfo>();
    private readonly Dictionary<int, List<GameObject>> roomDoorBlockers =
        new Dictionary<int, List<GameObject>>();
    private List<List<Doorway>> roomDoorways;
    private Transform generatedDungeonRoot;

    public IReadOnlyList<RoomInfo> Rooms => roomInfos;
    public bool IsGenerated { get; private set; }
    public event Action<GenerateDungeon> DungeonGenerated;

    private void Start()
    {
        Generate();
    }

    public void Generate()
    {
        IsGenerated = false;
        roomInfos.Clear();
        roomDoorBlockers.Clear();
        if (generatedDungeonRoot != null)
        {
            Destroy(generatedDungeonRoot.gameObject);
            generatedDungeonRoot = null;
        }

        if (!SettingsAreValid())
        {
            return;
        }

        int actualSeed = seed == 0 ? Environment.TickCount : seed;
        System.Random random = new System.Random(actualSeed);
        CellType[,] cells = new CellType[mapWidth, mapHeight];
        List<Room> rooms = CreateRooms(random);

        if (rooms.Count < 2)
        {
            Debug.LogError("Dungeon generation needs at least two rooms. Increase the map size or reduce room sizes/count.", this);
            return;
        }

        roomDoorways = new List<List<Doorway>>(rooms.Count);
        for (int i = 0; i < rooms.Count; i++)
        {
            roomDoorways.Add(new List<Doorway>());
        }

        foreach (Room room in rooms)
        {
            CarveRoom(cells, room);
        }

        ConnectRooms(cells, rooms, random);
        RenderDungeon(cells);
        MovePlayerToStart(rooms[0].Center);
        BuildRoomInfo(rooms);
        IsGenerated = true;
        if (DungeonGenerated != null)
        {
            DungeonGenerated(this);
        }

        if (rooms.Count < roomCount)
        {
            Debug.LogWarning($"Generated {rooms.Count} of {roomCount} requested rooms. Try a larger map or smaller rooms.", this);
        }
    }

    private bool SettingsAreValid()
    {
        int roomBoundaryMargin = corridorWidth + 3;
        if (mapWidth < 10
            || mapHeight < 10
            || roomCount < 2
            || corridorWidth < 1
            || corridorWidth > Mathf.Min(mapWidth, mapHeight) - 2
            || cellSize <= 0f
            || minRoomSize.x < 3
            || minRoomSize.y < 3
            || maxRoomSize.x < minRoomSize.x
            || maxRoomSize.y < minRoomSize.y
            || maxRoomSize.x > mapWidth - roomBoundaryMargin * 2
            || maxRoomSize.y > mapHeight - roomBoundaryMargin * 2)
        {
            Debug.LogError("Dungeon settings are invalid. Check map size, room sizes, room count, corridor width, and cell size.", this);
            return false;
        }

        return true;
    }

    private List<Room> CreateRooms(System.Random random)
    {
        List<Room> rooms = new List<Room>();
        Room startRoom = new Room
        {
            width = maxRoomSize.x,
            height = maxRoomSize.y,
            x = (mapWidth - maxRoomSize.x) / 2,
            y = (mapHeight - maxRoomSize.y) / 2
        };
        rooms.Add(startRoom);

        int roomBoundaryMargin = corridorWidth + 3;
        int attempts = roomCount * 80;
        for (int attempt = 0; attempt < attempts && rooms.Count < roomCount; attempt++)
        {
            int width = random.Next(minRoomSize.x, maxRoomSize.x + 1);
            int height = random.Next(minRoomSize.y, maxRoomSize.y + 1);
            Room candidate = new Room
            {
                x = random.Next(roomBoundaryMargin, mapWidth - width - roomBoundaryMargin + 1),
                y = random.Next(roomBoundaryMargin, mapHeight - height - roomBoundaryMargin + 1),
                width = width,
                height = height
            };

            bool overlaps = false;
            foreach (Room room in rooms)
            {
                if (candidate.Overlaps(room, corridorWidth + 2))
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
            {
                rooms.Add(candidate);
            }
        }

        return rooms;
    }

    private static void CarveRoom(CellType[,] cells, Room room)
    {
        for (int x = room.x; x < room.x + room.width; x++)
        {
            for (int y = room.y; y < room.y + room.height; y++)
            {
                cells[x, y] = CellType.Room;
            }
        }
    }

    private void ConnectRooms(CellType[,] cells, List<Room> rooms, System.Random random)
    {
        for (int i = 1; i < rooms.Count; i++)
        {
            Vector2Int current = rooms[i].Center;
            Vector2Int nearest = rooms[0].Center;
            int nearestRoomIndex = 0;
            int nearestDistance = int.MaxValue;

            for (int j = 0; j < i; j++)
            {
                Vector2Int candidate = rooms[j].Center;
                int dx = current.x - candidate.x;
                int dy = current.y - candidate.y;
                int distance = dx * dx + dy * dy;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = candidate;
                    nearestRoomIndex = j;
                }
            }

            Vector2Int start = GetDoorway(rooms[i], nearest);
            Vector2Int end = GetDoorway(rooms[nearestRoomIndex], current);
            List<Vector2Int> route = FindCorridorRoute(
                start,
                end,
                cells,
                rooms,
                i,
                nearestRoomIndex,
                random
            );

            if (route == null)
            {
                Debug.LogError($"Could not route a corridor between rooms {i} and {nearestRoomIndex}.", this);
                continue;
            }

            roomDoorways[i].Add(CreateDoorway(start, rooms[i]));
            roomDoorways[nearestRoomIndex].Add(CreateDoorway(end, rooms[nearestRoomIndex]));

            for (int point = 1; point < route.Count; point++)
            {
                Vector2Int from = route[point - 1];
                Vector2Int to = route[point];
                if (from.y == to.y)
                {
                    CarveHorizontalCorridor(cells, from.x, to.x, from.y);
                }
                else
                {
                    CarveVerticalCorridor(cells, from.y, to.y, from.x);
                }
            }
        }
    }

    private static Doorway CreateDoorway(Vector2Int cell, Room room)
    {
        return new Doorway
        {
            Cell = cell,
            IsVerticalBarrier = cell.x < room.x || cell.x >= room.x + room.width
        };
    }

    private void BuildRoomInfo(List<Room> rooms)
    {
        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];
            Vector3 bottomLeft = generatedDungeonRoot.TransformPoint(
                new Vector3(room.x * cellSize, room.y * cellSize, 0f));
            Vector3 bottomRight = generatedDungeonRoot.TransformPoint(
                new Vector3((room.x + room.width) * cellSize, room.y * cellSize, 0f));
            Vector3 topLeft = generatedDungeonRoot.TransformPoint(
                new Vector3(room.x * cellSize, (room.y + room.height) * cellSize, 0f));
            Vector3 topRight = generatedDungeonRoot.TransformPoint(
                new Vector3((room.x + room.width) * cellSize, (room.y + room.height) * cellSize, 0f));

            Doorway[] roomDoorwayCells = roomDoorways[i].ToArray();
            DoorwayInfo[] doorways = new DoorwayInfo[roomDoorwayCells.Length];
            for (int doorwayIndex = 0; doorwayIndex < roomDoorwayCells.Length; doorwayIndex++)
            {
                Doorway doorway = roomDoorwayCells[doorwayIndex];
                Vector2 size = doorway.IsVerticalBarrier
                    ? new Vector2(cellSize * 0.3f, (corridorWidth + 0.2f) * cellSize)
                    : new Vector2((corridorWidth + 0.2f) * cellSize, cellSize * 0.3f);

                doorways[doorwayIndex] = new DoorwayInfo
                {
                    LocalPosition = new Vector2(
                        (doorway.Cell.x + 0.5f) * cellSize,
                        (doorway.Cell.y + 0.5f) * cellSize),
                    LocalSize = size
                };
            }

            Vector3 center = generatedDungeonRoot.TransformPoint(
                new Vector3((room.Center.x + 0.5f) * cellSize, (room.Center.y + 0.5f) * cellSize, 0f));
            Vector2 min = new Vector2(
                Mathf.Min(Mathf.Min(bottomLeft.x, bottomRight.x), Mathf.Min(topLeft.x, topRight.x)),
                Mathf.Min(Mathf.Min(bottomLeft.y, bottomRight.y), Mathf.Min(topLeft.y, topRight.y)));
            Vector2 max = new Vector2(
                Mathf.Max(Mathf.Max(bottomLeft.x, bottomRight.x), Mathf.Max(topLeft.x, topRight.x)),
                Mathf.Max(Mathf.Max(bottomLeft.y, bottomRight.y), Mathf.Max(topLeft.y, topRight.y)));

            roomInfos.Add(new RoomInfo
            {
                Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y),
                Center = center,
                Doorways = doorways
            });
        }
    }

    public void SetRoomDoorwaysBlocked(int roomIndex, bool blocked)
    {
        if (!IsGenerated || generatedDungeonRoot == null)
        {
            Debug.LogError("Cannot change room doorways before the dungeon is generated.", this);
            return;
        }

        if (roomIndex < 0 || roomIndex >= roomInfos.Count)
        {
            Debug.LogError($"Room index {roomIndex} is outside the generated dungeon.", this);
            return;
        }

        if (!blocked)
        {
            if (roomDoorBlockers.TryGetValue(roomIndex, out List<GameObject> existingBlockers))
            {
                foreach (GameObject blocker in existingBlockers)
                {
                    if (blocker != null)
                    {
                        Destroy(blocker);
                    }
                }

                roomDoorBlockers.Remove(roomIndex);
            }

            return;
        }

        if (roomDoorBlockers.ContainsKey(roomIndex))
        {
            return;
        }

        List<GameObject> blockers = new List<GameObject>();
        foreach (DoorwayInfo doorway in roomInfos[roomIndex].Doorways)
        {
            GameObject blocker = new GameObject("Room Door Blocker");
            blocker.transform.SetParent(generatedDungeonRoot, false);
            blocker.transform.localPosition = doorway.LocalPosition;

            SpriteRenderer spriteRenderer = blocker.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = GetSquareSprite();
            spriteRenderer.color = wallColor;
            spriteRenderer.sortingOrder = 0;

            Vector2 spriteSize = spriteRenderer.sprite.bounds.size;
            blocker.transform.localScale = new Vector3(
                doorway.LocalSize.x / spriteSize.x,
                doorway.LocalSize.y / spriteSize.y,
                1f);

            BoxCollider2D blockerCollider = blocker.AddComponent<BoxCollider2D>();
            blockerCollider.size = spriteSize;
            blockers.Add(blocker);
        }

        roomDoorBlockers.Add(roomIndex, blockers);
    }

    private static Vector2Int GetDoorway(Room room, Vector2Int target)
    {
        Vector2Int center = room.Center;
        int deltaX = target.x - center.x;
        int deltaY = target.y - center.y;

        if (Mathf.Abs(deltaX) >= Mathf.Abs(deltaY))
        {
            return deltaX >= 0
                ? new Vector2Int(room.x + room.width, center.y)
                : new Vector2Int(room.x - 1, center.y);
        }

        return deltaY >= 0
            ? new Vector2Int(center.x, room.y + room.height)
            : new Vector2Int(center.x, room.y - 1);
    }

    private List<Vector2Int> FindCorridorRoute(
        Vector2Int start,
        Vector2Int end,
        CellType[,] cells,
        List<Room> rooms,
        int startRoomIndex,
        int endRoomIndex,
        System.Random random)
    {
        List<Vector2Int> bestRoute = null;
        int bestLength = int.MaxValue;

        EvaluateRoute(
            new List<Vector2Int> { start, new Vector2Int(end.x, start.y), end },
            cells,
            rooms,
            startRoomIndex,
            endRoomIndex,
            random,
            ref bestRoute,
            ref bestLength
        );
        EvaluateRoute(
            new List<Vector2Int> { start, new Vector2Int(start.x, end.y), end },
            cells,
            rooms,
            startRoomIndex,
            endRoomIndex,
            random,
            ref bestRoute,
            ref bestLength
        );

        for (int laneX = 2; laneX < mapWidth - 2; laneX++)
        {
            EvaluateRoute(
                new List<Vector2Int>
                {
                    start,
                    new Vector2Int(laneX, start.y),
                    new Vector2Int(laneX, end.y),
                    end
                },
                cells,
                rooms,
                startRoomIndex,
                endRoomIndex,
                random,
                ref bestRoute,
                ref bestLength
            );
        }

        for (int laneY = 2; laneY < mapHeight - 2; laneY++)
        {
            EvaluateRoute(
                new List<Vector2Int>
                {
                    start,
                    new Vector2Int(start.x, laneY),
                    new Vector2Int(end.x, laneY),
                    end
                },
                cells,
                rooms,
                startRoomIndex,
                endRoomIndex,
                random,
                ref bestRoute,
                ref bestLength
            );
        }

        return bestRoute;
    }

    private void EvaluateRoute(
        List<Vector2Int> route,
        CellType[,] cells,
        List<Room> rooms,
        int startRoomIndex,
        int endRoomIndex,
        System.Random random,
        ref List<Vector2Int> bestRoute,
        ref int bestLength)
    {
        if (!IsRouteClear(route, cells, rooms, startRoomIndex, endRoomIndex))
        {
            return;
        }

        int length = 0;
        for (int i = 1; i < route.Count; i++)
        {
            length += Mathf.Abs(route[i].x - route[i - 1].x)
                + Mathf.Abs(route[i].y - route[i - 1].y);
        }

        if (length < bestLength || (length == bestLength && random.Next(2) == 0))
        {
            bestLength = length;
            bestRoute = route;
        }
    }

    private bool IsRouteClear(
        List<Vector2Int> route,
        CellType[,] cells,
        List<Room> rooms,
        int startRoomIndex,
        int endRoomIndex)
    {
        int corridorStartOffset = -(corridorWidth - 1) / 2;
        int clearStartOffset = corridorStartOffset - 1;
        int clearEndOffset = corridorStartOffset + corridorWidth;

        for (int segment = 1; segment < route.Count; segment++)
        {
            Vector2Int start = route[segment - 1];
            Vector2Int end = route[segment];
            bool horizontal = start.y == end.y;

            if (!horizontal && start.x != end.x)
            {
                return false;
            }

            int from = horizontal ? Mathf.Min(start.x, end.x) : Mathf.Min(start.y, end.y);
            int to = horizontal ? Mathf.Max(start.x, end.x) : Mathf.Max(start.y, end.y);
            for (int position = from; position <= to; position++)
            {
                int centerX = horizontal ? position : start.x;
                int centerY = horizontal ? start.y : position;

                if (cells[centerX, centerY] == CellType.Corridor)
                {
                    return false;
                }

                foreach (Room room in rooms)
                {
                    if (room.Contains(centerX, centerY))
                    {
                        return false;
                    }
                }

                for (int offset = clearStartOffset; offset <= clearEndOffset; offset++)
                {
                    int x = horizontal ? centerX : centerX + offset;
                    int y = horizontal ? centerY + offset : centerY;
                    if (x <= 0 || x >= mapWidth - 1 || y <= 0 || y >= mapHeight - 1)
                    {
                        return false;
                    }

                    if (cells[x, y] == CellType.Corridor)
                    {
                        return false;
                    }

                    for (int roomIndex = 0; roomIndex < rooms.Count; roomIndex++)
                    {
                        if (roomIndex != startRoomIndex
                            && roomIndex != endRoomIndex
                            && rooms[roomIndex].Contains(x, y))
                        {
                            return false;
                        }
                    }
                }
            }
        }

        return true;
    }

    private void CarveHorizontalCorridor(CellType[,] cells, int startX, int endX, int centerY)
    {
        int startOffset = -(corridorWidth - 1) / 2;
        for (int x = Mathf.Min(startX, endX); x <= Mathf.Max(startX, endX); x++)
        {
            for (int offset = startOffset; offset < startOffset + corridorWidth; offset++)
            {
                SetCorridorCell(cells, x, centerY + offset);
            }
        }
    }

    private void CarveVerticalCorridor(CellType[,] cells, int startY, int endY, int centerX)
    {
        int startOffset = -(corridorWidth - 1) / 2;
        for (int y = Mathf.Min(startY, endY); y <= Mathf.Max(startY, endY); y++)
        {
            for (int offset = startOffset; offset < startOffset + corridorWidth; offset++)
            {
                SetCorridorCell(cells, centerX + offset, y);
            }
        }
    }

    private static void SetCorridorCell(CellType[,] cells, int x, int y)
    {
        if (x >= 0 && x < cells.GetLength(0)
            && y >= 0 && y < cells.GetLength(1)
            && cells[x, y] == CellType.Wall)
        {
            cells[x, y] = CellType.Corridor;
        }
    }

    private void RenderDungeon(CellType[,] cells)
    {
        GameObject gridObject = new GameObject("Generated Dungeon");
        gridObject.transform.SetParent(transform, false);
        gridObject.transform.localPosition = new Vector3(
            -mapWidth * cellSize * 0.5f,
            -mapHeight * cellSize * 0.5f,
            0f
        );
        generatedDungeonRoot = gridObject.transform;

        Grid grid = gridObject.AddComponent<Grid>();
        grid.cellSize = new Vector3(cellSize, cellSize, 1f);
        grid.cellGap = Vector3.zero;

        Tilemap roomMap = CreateTilemap(gridObject.transform, "Rooms", -3);
        Tilemap corridorMap = CreateTilemap(gridObject.transform, "Corridors", -2);
        Tilemap wallMap = CreateTilemap(gridObject.transform, "Walls", -1);
        wallMap.gameObject.AddComponent<TilemapCollider2D>();

        Tile roomTile = CreateTile(roomColor, Tile.ColliderType.None);
        Tile corridorTile = CreateTile(corridorColor, Tile.ColliderType.None);
        Tile wallTile = CreateTile(wallColor, Tile.ColliderType.Grid);

        for (int x = 0; x < mapWidth; x++)
        {
            for (int y = 0; y < mapHeight; y++)
            {
                Vector3Int cell = new Vector3Int(x, y, 0);
                switch (cells[x, y])
                {
                    case CellType.Room:
                        roomMap.SetTile(cell, roomTile);
                        break;
                    case CellType.Corridor:
                        corridorMap.SetTile(cell, corridorTile);
                        break;
                    default:
                        wallMap.SetTile(cell, wallTile);
                        break;
                }
            }
        }
    }

    private static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder)
    {
        GameObject tilemapObject = new GameObject(name);
        tilemapObject.transform.SetParent(parent, false);
        Tilemap tilemap = tilemapObject.AddComponent<Tilemap>();
        tilemap.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
        tilemapObject.AddComponent<TilemapRenderer>().sortingOrder = sortingOrder;
        return tilemap;
    }

    private Tile CreateTile(Color color, Tile.ColliderType colliderType)
    {
        Tile tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = GetSquareSprite();
        tile.color = color;
        tile.colliderType = colliderType;
        return tile;
    }

    private Sprite GetSquareSprite()
    {
        if (squareSprite == null)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            squareSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f / (cellSize * TileRenderOverlap)
            );
        }

        return squareSprite;
    }

    private void MovePlayerToStart(Vector2Int cell)
    {
        if (player == null)
        {
            return;
        }

        Vector3 worldPosition = generatedDungeonRoot.TransformPoint(new Vector3(
            (cell.x + 0.5f) * cellSize,
            (cell.y + 0.5f) * cellSize,
            0f
        ));

        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
        if (playerBody != null)
        {
            playerBody.position = worldPosition;
        }
        else
        {
            player.position = worldPosition;
        }
    }
}
