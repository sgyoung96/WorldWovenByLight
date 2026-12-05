using System.Collections.Generic;
using UnityEngine;

public sealed class PrismProximityDisplay : MonoBehaviour
{
    [SerializeField] private Font font;

    private readonly HashSet<PrismProximity> nearbyPrisms = new();
    private GUIStyle labelStyle;

    public bool SuppressHint { get; set; }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent(out PrismProximity prism))
            nearbyPrisms.Add(prism);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.TryGetComponent(out PrismProximity prism))
            nearbyPrisms.Remove(prism);
    }

    private void OnDisable()
    {
        nearbyPrisms.Clear();
    }

    public bool CanInspect(PrismProximity prism)
    {
        return prism && prism.isActiveAndEnabled &&
            !string.IsNullOrWhiteSpace(prism.ProximityText) && nearbyPrisms.Contains(prism);
    }

    public PrismProximity FindClosest()
    {
        PrismProximity closest = null;
        float closestDistance = float.PositiveInfinity;
        foreach (PrismProximity prism in nearbyPrisms)
        {
            if (!prism || !prism.isActiveAndEnabled || string.IsNullOrWhiteSpace(prism.ProximityText))
                continue;

            float distance = ((Vector2)(prism.transform.position - transform.position)).sqrMagnitude;
            if (distance < closestDistance)
            {
                closest = prism;
                closestDistance = distance;
            }
        }

        return closest;
    }

    private void OnGUI()
    {
        if (SuppressHint || Event.current.type != EventType.Repaint)
            return;

        PrismProximity closest = FindClosest();
        if (!closest)
            return;

        labelStyle ??= new GUIStyle(GUI.skin.label)
        {
            font = this.font,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        labelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.034f), 18, 64);

        var content = new GUIContent(closest.ProximityText);
        float width = labelStyle.CalcSize(content).x + labelStyle.fontSize * 1.5f;
        float height = labelStyle.fontSize * 1.7f;
        var bounds = new Rect((Screen.width - width) * 0.5f,
            Screen.height - height - Screen.height * 0.065f, width, height);

        Color previousColor = GUI.color;
        GUI.color = new Color(0.10f, 0.07f, 0.16f, 0.9f);
        GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Label(bounds, content, labelStyle);
    }
}
