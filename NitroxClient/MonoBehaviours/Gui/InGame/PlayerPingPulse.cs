using NitroxClient.GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace NitroxClient.MonoBehaviours.Gui.InGame;

/// <summary>
///     A player ping in the world (COOP_FEATURES_SPEC F2): a ring around the ping that grows and fades, again every
///     <see cref="PingRules.PulsePeriod" />, and a short light that pulses with it. A child of the ping, so it moves with a
///     ping that follows its target and goes when the ping goes.
/// </summary>
/// <remarks>
///     The ring is a UI image on a world-space canvas, drawn with the default UI shader, which every uGUI game has; a
///     shader looked up by name may not be in the build. Its texture is drawn here, so no asset bundle is needed.
/// </remarks>
internal sealed class PlayerPingPulse : MonoBehaviour
{
    private const int RING_TEXTURE_SIZE = 128;

    /// <summary>The canvas is this many units wide; the ring's scale turns it into metres.</summary>
    private const float RING_CANVAS_SIZE = 100f;

    private const float RING_MAX_ALPHA = 0.85f;

    /// <summary>Short, so it lights the target and what is right next to it. It has no shadows, so it would shine through walls.</summary>
    private const float LIGHT_RANGE = 5f;

    private const float LIGHT_MAX_INTENSITY = 1.5f;

    private static Sprite? ringSprite;

    private RectTransform ring = null!;
    private Image ringImage = null!;
    private Light pulseLight = null!;
    private Color color;
    private float period;
    private float startTime;

    public Image RingImage => ringImage;
    public Light PulseLight => pulseLight;
    public float Period => period;

    public static PlayerPingPulse Attach(GameObject ping, Color color, float period)
    {
        GameObject pulseObject = new("Pulse");
        pulseObject.transform.SetParent(ping.transform, false);
        PlayerPingPulse pulse = pulseObject.AddComponent<PlayerPingPulse>();
        pulse.color = color;
        pulse.period = period;
        pulse.startTime = Time.time;

        GameObject ringObject = new("Ring");
        ringObject.transform.SetParent(pulseObject.transform, false);
        Canvas canvas = ringObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        pulse.ring = (RectTransform)ringObject.transform;
        pulse.ring.sizeDelta = new Vector2(RING_CANVAS_SIZE, RING_CANVAS_SIZE);
        pulse.ringImage = ringObject.AddComponent<Image>();
        pulse.ringImage.sprite = GetRingSprite();
        pulse.ringImage.raycastTarget = false;
        pulse.ringImage.color = color;

        GameObject lightObject = new("Light");
        lightObject.transform.SetParent(pulseObject.transform, false);
        pulse.pulseLight = lightObject.AddComponent<Light>();
        pulse.pulseLight.type = LightType.Point;
        pulse.pulseLight.range = LIGHT_RANGE;
        pulse.pulseLight.color = color;
        pulse.pulseLight.shadows = LightShadows.None;

        pulse.Apply();
        return pulse;
    }

    private void LateUpdate()
    {
        Apply();
    }

    private void Apply()
    {
        Camera camera = MainCamera.camera;
        if (!camera)
        {
            return;
        }
        Vector3 toPing = transform.position - camera.transform.position;
        float distance = toPing.magnitude;
        bool show = distance >= PingRules.PULSE_MIN_CAMERA_DISTANCE;
        if (ring.gameObject.activeSelf != show)
        {
            ring.gameObject.SetActive(show);
        }
        pulseLight.enabled = show;
        if (!show)
        {
            return;
        }

        float phase = PingRules.PulsePhase(Time.time - startTime, period);
        float strength = PingRules.PulseStrength(phase);
        // Faces the camera, so it is a circle from any side.
        ring.rotation = Quaternion.LookRotation(toPing, camera.transform.up);
        ring.localScale = Vector3.one * (PingRules.PulseDiameter(phase, distance) / RING_CANVAS_SIZE);
        ringImage.color = new Color(color.r, color.g, color.b, RING_MAX_ALPHA * strength);
        pulseLight.intensity = LIGHT_MAX_INTENSITY * strength;
    }

    /// <summary>A white ring with soft edges, drawn once; the image tints it.</summary>
    private static Sprite GetRingSprite()
    {
        if (ringSprite)
        {
            return ringSprite;
        }
        Texture2D texture = new(RING_TEXTURE_SIZE, RING_TEXTURE_SIZE, TextureFormat.RGBA32, false)
        {
            name = "Nitrox_PlayerPingRing",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        Color32[] pixels = new Color32[RING_TEXTURE_SIZE * RING_TEXTURE_SIZE];
        float centre = (RING_TEXTURE_SIZE - 1) / 2f;
        for (int y = 0; y < RING_TEXTURE_SIZE; y++)
        {
            for (int x = 0; x < RING_TEXTURE_SIZE; x++)
            {
                // 0 at the centre, 1 at the texture's edge.
                float radius = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / (RING_TEXTURE_SIZE / 2f);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.82f, radius)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 0.99f, radius)));
                pixels[y * RING_TEXTURE_SIZE + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        ringSprite = Sprite.Create(texture, new Rect(0, 0, RING_TEXTURE_SIZE, RING_TEXTURE_SIZE), new Vector2(0.5f, 0.5f), RING_TEXTURE_SIZE);
        ringSprite.name = texture.name;
        ringSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return ringSprite;
    }
}
