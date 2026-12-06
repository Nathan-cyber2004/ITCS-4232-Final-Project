using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    private enum MiniMapPlacement
    {
        BesideLives,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        Center,
        Custom
    }

    [SerializeField] private PlayerMovement player;
    [SerializeField] private GenerateDungeon dungeonGenerator;
    [SerializeField] private RectTransform livesContainer;
    [SerializeField] private MiniMapPlacement miniMapPlacement = MiniMapPlacement.BesideLives;
    [SerializeField, Tooltip("Canvas-unit adjustment for presets; the anchored position for Center and Custom.")]
    private Vector2 miniMapOffset;
    [SerializeField, Tooltip("Normalized Canvas anchor used by the Custom placement (0 to 1 on each axis).")]
    private Vector2 customMiniMapAnchor = new Vector2(0.5f, 0.5f);
    [SerializeField] private Vector2 miniMapSize = new Vector2(190f, 110f);
    [SerializeField] private Vector2 miniMapPadding = new Vector2(10f, 8f);
    [SerializeField, Min(1f)] private float roomMarkerSize = 8f;
    [SerializeField, Min(1f)] private float playerMarkerSize = 10f;
    [SerializeField, Min(0f)] private float livesToMapGap = 12f;
    [SerializeField] private Color playerMarkerColor = new Color(0.1f, 0.45f, 1f, 1f);

    private readonly List<Image> heartImages = new List<Image>();
    private RectTransform miniMapRect;
    private Image playerMarker;
    private Rect dungeonBounds;
    private Sprite squareSprite;
    private Sprite circleSprite;

    private void Awake()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
        }

        if (dungeonGenerator == null)
        {
            dungeonGenerator = FindFirstObjectByType<GenerateDungeon>();
        }

        if (livesContainer == null)
        {
            Transform livesTransform = transform.Find("Lives");
            if (livesTransform != null)
            {
                livesContainer = livesTransform as RectTransform;
            }
        }

        CacheHeartImages();
    }

    private void OnEnable()
    {
        if (player != null)
        {
            player.HealthChanged += UpdateHeartDisplay;
        }

        if (dungeonGenerator != null)
        {
            dungeonGenerator.DungeonGenerated += OnDungeonGenerated;
        }
    }

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("HUDController could not find the player.", this);
        }
        else
        {
            UpdateHeartDisplay(player.CurrentHealth);
            if (heartImages.Count < player.MaxHealth)
            {
                Debug.LogWarning("The HUD has fewer heart images than the player's maximum health.", this);
            }
        }

        if (heartImages.Count == 0)
        {
            Debug.LogWarning("HUDController could not find any heart images under Lives.", this);
        }

        if (dungeonGenerator == null)
        {
            Debug.LogError("HUDController could not find the dungeon generator.", this);
        }
        else if (dungeonGenerator.IsGenerated)
        {
            BuildMiniMap();
        }
    }

    private void LateUpdate()
    {
        if (playerMarker == null)
        {
            return;
        }

        if (player == null)
        {
            playerMarker.gameObject.SetActive(false);
            return;
        }

        playerMarker.gameObject.SetActive(true);
        playerMarker.rectTransform.anchoredPosition = WorldToMiniMap(player.transform.position);
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.HealthChanged -= UpdateHeartDisplay;
        }

        if (dungeonGenerator != null)
        {
            dungeonGenerator.DungeonGenerated -= OnDungeonGenerated;
        }
    }

    private void OnDestroy()
    {
        DestroySprite(squareSprite);
        DestroySprite(circleSprite);
    }

    private void CacheHeartImages()
    {
        if (livesContainer == null)
        {
            return;
        }

        Image[] images = livesContainer.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            if (image.gameObject.name.StartsWith("heart_"))
            {
                heartImages.Add(image);
            }
        }

        heartImages.Sort((left, right) =>
            right.rectTransform.anchoredPosition.x.CompareTo(left.rectTransform.anchoredPosition.x));
    }

    private void UpdateHeartDisplay(int health)
    {
        for (int i = 0; i < heartImages.Count; i++)
        {
            if (heartImages[i] != null)
            {
                heartImages[i].gameObject.SetActive(i < health);
            }
        }
    }

    private void OnDungeonGenerated(GenerateDungeon generator)
    {
        if (generator == dungeonGenerator)
        {
            BuildMiniMap();
        }
    }

    private void BuildMiniMap()
    {
        if (dungeonGenerator.Rooms.Count == 0)
        {
            Debug.LogError("Cannot build the minimap because the dungeon has no rooms.", this);
            return;
        }

        EnsureMiniMapRoot();
        if (miniMapRect == null)
        {
            return;
        }

        for (int i = miniMapRect.childCount - 1; i >= 0; i--)
        {
            Destroy(miniMapRect.GetChild(i).gameObject);
        }

        playerMarker = null;
        CalculateDungeonBounds();
        EnsureMarkerSprites();

        for (int i = 0; i < dungeonGenerator.Rooms.Count; i++)
        {
            GenerateDungeon.RoomInfo room = dungeonGenerator.Rooms[i];
            Image roomMarker = CreateMarker(
                $"Room {i + 1}",
                squareSprite,
                Color.white,
                new Vector2(roomMarkerSize, roomMarkerSize));
            roomMarker.rectTransform.anchoredPosition = WorldToMiniMap(room.Center);
        }

        playerMarker = CreateMarker(
            "Player Marker",
            circleSprite,
            playerMarkerColor,
            new Vector2(playerMarkerSize, playerMarkerSize));
        if (player != null)
        {
            playerMarker.rectTransform.anchoredPosition = WorldToMiniMap(player.transform.position);
        }
    }

    private void EnsureMiniMapRoot()
    {
        if (miniMapRect != null)
        {
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("HUDController must be attached to a Canvas.", this);
            enabled = false;
            return;
        }

        GameObject miniMapObject = new GameObject("MiniMap", typeof(RectTransform));
        miniMapObject.layer = gameObject.layer;
        miniMapRect = miniMapObject.GetComponent<RectTransform>();
        miniMapRect.SetParent(canvas.transform, false);
        miniMapRect.sizeDelta = miniMapSize;
        ConfigureMiniMapPlacement();
    }

    private void ConfigureMiniMapPlacement()
    {
        miniMapRect.pivot = new Vector2(0.5f, 0.5f);
        if (miniMapPlacement == MiniMapPlacement.BesideLives && livesContainer != null)
        {
            miniMapRect.anchorMin = livesContainer.anchorMin;
            miniMapRect.anchorMax = livesContainer.anchorMax;

            float rightEdge = 0f;
            float heartCenterY = 0f;
            int positionedHeartCount = 0;
            foreach (Image heart in heartImages)
            {
                if (heart == null)
                {
                    continue;
                }

                Vector3[] corners = new Vector3[4];
                heart.rectTransform.GetWorldCorners(corners);
                Vector3 topRight = livesContainer.InverseTransformPoint(corners[2]);
                rightEdge = Mathf.Max(rightEdge, topRight.x);
                heartCenterY += heart.rectTransform.localPosition.y;
                positionedHeartCount++;
            }

            if (positionedHeartCount > 0)
            {
                heartCenterY /= positionedHeartCount;
            }

            miniMapRect.anchoredPosition = livesContainer.anchoredPosition
                + new Vector2(rightEdge + livesToMapGap + miniMapSize.x * miniMapRect.pivot.x, heartCenterY)
                + miniMapOffset;
            return;
        }

        switch (miniMapPlacement)
        {
            case MiniMapPlacement.BesideLives:
            case MiniMapPlacement.TopLeft:
                SetAnchoredPlacement(Vector2.up, Vector2.up, new Vector2(24f, -24f));
                break;
            case MiniMapPlacement.TopRight:
                SetAnchoredPlacement(Vector2.one, Vector2.one, new Vector2(-24f, -24f));
                break;
            case MiniMapPlacement.BottomLeft:
                SetAnchoredPlacement(Vector2.zero, Vector2.zero, new Vector2(24f, 24f));
                break;
            case MiniMapPlacement.BottomRight:
                SetAnchoredPlacement(Vector2.right, Vector2.right, new Vector2(-24f, 24f));
                break;
            case MiniMapPlacement.Center:
                SetAnchoredPlacement(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
                break;
            case MiniMapPlacement.Custom:
                Vector2 anchor = new Vector2(
                    Mathf.Clamp01(customMiniMapAnchor.x),
                    Mathf.Clamp01(customMiniMapAnchor.y));
                SetAnchoredPlacement(anchor, anchor, Vector2.zero);
                break;
        }
    }

    private void SetAnchoredPlacement(Vector2 anchor, Vector2 pivot, Vector2 defaultPosition)
    {
        miniMapRect.anchorMin = anchor;
        miniMapRect.anchorMax = anchor;
        miniMapRect.pivot = pivot;
        miniMapRect.anchoredPosition = defaultPosition + miniMapOffset;
    }

    private void CalculateDungeonBounds()
    {
        Rect firstRoom = dungeonGenerator.Rooms[0].Bounds;
        float minX = firstRoom.xMin;
        float minY = firstRoom.yMin;
        float maxX = firstRoom.xMax;
        float maxY = firstRoom.yMax;

        for (int i = 1; i < dungeonGenerator.Rooms.Count; i++)
        {
            Rect roomBounds = dungeonGenerator.Rooms[i].Bounds;
            minX = Mathf.Min(minX, roomBounds.xMin);
            minY = Mathf.Min(minY, roomBounds.yMin);
            maxX = Mathf.Max(maxX, roomBounds.xMax);
            maxY = Mathf.Max(maxY, roomBounds.yMax);
        }

        dungeonBounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    private Vector2 WorldToMiniMap(Vector2 worldPosition)
    {
        float horizontalPadding = Mathf.Min(miniMapPadding.x, miniMapRect.rect.width * 0.5f);
        float verticalPadding = Mathf.Min(miniMapPadding.y, miniMapRect.rect.height * 0.5f);
        float drawableWidth = Mathf.Max(0f, miniMapRect.rect.width - horizontalPadding * 2f);
        float drawableHeight = Mathf.Max(0f, miniMapRect.rect.height - verticalPadding * 2f);
        float scale = Mathf.Min(
            drawableWidth / Mathf.Max(dungeonBounds.width, 0.01f),
            drawableHeight / Mathf.Max(dungeonBounds.height, 0.01f));

        float contentWidth = dungeonBounds.width * scale;
        float contentHeight = dungeonBounds.height * scale;
        float x = -miniMapRect.rect.width * 0.5f
            + horizontalPadding
            + (drawableWidth - contentWidth) * 0.5f
            + (Mathf.Clamp(worldPosition.x, dungeonBounds.xMin, dungeonBounds.xMax) - dungeonBounds.xMin) * scale;
        float y = -miniMapRect.rect.height * 0.5f
            + verticalPadding
            + (drawableHeight - contentHeight) * 0.5f
            + (Mathf.Clamp(worldPosition.y, dungeonBounds.yMin, dungeonBounds.yMax) - dungeonBounds.yMin) * scale;
        return new Vector2(x, y);
    }

    private Image CreateMarker(string markerName, Sprite sprite, Color color, Vector2 size)
    {
        GameObject markerObject = new GameObject(markerName, typeof(RectTransform), typeof(Image));
        markerObject.layer = gameObject.layer;
        RectTransform markerRect = markerObject.GetComponent<RectTransform>();
        markerRect.SetParent(miniMapRect, false);
        markerRect.anchorMin = new Vector2(0.5f, 0.5f);
        markerRect.anchorMax = new Vector2(0.5f, 0.5f);
        markerRect.pivot = new Vector2(0.5f, 0.5f);
        markerRect.sizeDelta = size;

        Image image = markerObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void EnsureMarkerSprites()
    {
        if (squareSprite == null)
        {
            squareSprite = CreateSolidSprite();
        }

        if (circleSprite == null)
        {
            circleSprite = CreateCircleSprite();
        }
    }

    private static Sprite CreateSolidSprite()
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
    }

    private static Sprite CreateCircleSprite()
    {
        const int textureSize = 16;
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        Color32[] pixels = new Color32[textureSize * textureSize];
        float center = (textureSize - 1) * 0.5f;
        float radiusSquared = center * center;

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                float offsetX = x - center;
                float offsetY = y - center;
                pixels[y * textureSize + x] = offsetX * offsetX + offsetY * offsetY <= radiusSquared
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(255, 255, 255, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(
            texture,
            new Rect(0f, 0f, textureSize, textureSize),
            new Vector2(0.5f, 0.5f),
            1f);
    }

    private static void DestroySprite(Sprite sprite)
    {
        if (sprite != null)
        {
            Texture2D texture = sprite.texture;
            Destroy(sprite);
            if (texture != null)
            {
                Destroy(texture);
            }
        }
    }
}
