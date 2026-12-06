using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class WeaponDropLifetime : MonoBehaviour
{
    private const float DefaultOffscreenLifetime = 7f;

    private readonly Plane[] cameraPlanes = new Plane[6];
    private SpriteRenderer spriteRenderer;
    private Camera trackingCamera;
    private float offscreenTime;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Initialize(Camera cameraToTrack)
    {
        trackingCamera = cameraToTrack != null ? cameraToTrack : Camera.main;
        if (trackingCamera == null)
        {
            Debug.LogError("Weapon drops require a camera to track their visibility.", this);
            enabled = false;
            return;
        }
    }

    private void Update()
    {
        GeometryUtility.CalculateFrustumPlanes(trackingCamera, cameraPlanes);
        if (GeometryUtility.TestPlanesAABB(cameraPlanes, spriteRenderer.bounds))
        {
            offscreenTime = 0f;
            return;
        }

        offscreenTime += Time.deltaTime;
        if (offscreenTime >= DefaultOffscreenLifetime)
        {
            Destroy(gameObject);
        }
    }
}
