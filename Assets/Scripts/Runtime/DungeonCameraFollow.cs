using UnityEngine;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera), typeof(PixelPerfectCamera))]
public sealed class DungeonCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Rect roomBounds = new Rect(0f, 0f, 32f, 22f);
    [SerializeField, Min(0.01f)] private float smoothTime = 0.14f;
    [SerializeField, Min(0f)] private float shakeDuration = 0.12f;
    [SerializeField, Range(0, 4)] private int shakePixels = 2;

    private PixelPerfectCamera pixelCamera;
    private Vector2 halfView;
    private Vector2 velocity;
    private Vector2 followPosition;
    private float shakeUntil;
    private float shakeStrength;
    private Transform cinematicTarget;

    private void Awake()
    {
        pixelCamera = GetComponent<PixelPerfectCamera>();
        halfView = new Vector2(pixelCamera.refResolutionX, pixelCamera.refResolutionY)
            / (2f * pixelCamera.assetsPPU);
    }

    private void Start()
    {
        if (target != null)
        {
            followPosition = ClampToRoom(target.position);
            PositionCamera(followPosition);
        }
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector2 destination = ClampToRoom(cinematicTarget != null ? cinematicTarget.position : target.position);
        followPosition = Vector2.SmoothDamp(followPosition, destination, ref velocity, smoothTime);
        // The Pixel Perfect Camera snaps the view. Keep the smoothing position continuous.
        PositionCamera(ClampToRoom(followPosition + ShakeOffset()));
    }

    public void Shake(float strength = 1f)
    {
        if (GameOptions.Current.shake == 0) return;
        if (Time.time < shakeUntil && strength < shakeStrength) return;
        shakeStrength = Mathf.Clamp01(strength);
        shakeUntil = Time.time + shakeDuration;
    }
    public void Focus(Transform focus) => cinematicTarget = focus;

    private Vector2 ShakeOffset()
    {
        float remaining = shakeUntil - Time.time;
        if (remaining <= 0f || shakeDuration <= 0f)
            return Vector2.zero;

        int step = Mathf.FloorToInt((shakeDuration - remaining) * 30f);
        float intensity = shakeStrength * GameOptions.Current.shake / 100f;
        int pixels = Mathf.RoundToInt(shakePixels * intensity * remaining / shakeDuration);
        return new Vector2(step % 2 == 0 ? pixels : -pixels, step % 3 == 0 ? pixels : 0) / pixelCamera.assetsPPU;
    }

    private Vector2 ClampToRoom(Vector2 position)
    {
        Vector2 margin = Vector2.Min(halfView, roomBounds.size * 0.5f);
        return new Vector2(
            Mathf.Clamp(position.x, roomBounds.xMin + margin.x, roomBounds.xMax - margin.x),
            Mathf.Clamp(position.y, roomBounds.yMin + margin.y - .75f, roomBounds.yMax - margin.y + 3.5f));
    }

    private void PositionCamera(Vector2 position)
    {
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }
}
