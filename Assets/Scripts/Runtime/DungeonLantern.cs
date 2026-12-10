using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Light2D))]
public sealed class DungeonLantern : MonoBehaviour
{
    [SerializeField, Min(1f)] private float visibleDistance = 13f;
    [SerializeField, Range(0f, 0.25f)] private float flicker = 0.13f;
    private Transform viewer;
    private Light2D lamp;
    private float rest;
    private float phase;

    public void SetIntensity(float value) => rest = value;

    private void Start()
    {
        viewer = Camera.main != null ? Camera.main.transform : null;
        lamp = GetComponent<Light2D>();
        rest = lamp.intensity;
        phase = transform.position.x * 1.37f + transform.position.y * 0.71f;
    }

    private void LateUpdate()
    {
        lamp.enabled = viewer != null &&
            ((Vector2)(viewer.position - transform.position)).sqrMagnitude <= visibleDistance * visibleDistance;
        if (lamp.enabled)
            lamp.intensity = GameOptions.Current.reduceFlashes ? rest :
                rest * (1f + flicker * (2f * Mathf.PerlinNoise(Time.time * 3f, phase) - 1f));
    }
}
