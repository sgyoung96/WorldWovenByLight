using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class PrismProximity : MonoBehaviour
{
    [SerializeField] private string proximityTextKey;
    [SerializeField] private string[] inspectionTextKeys;
    [SerializeField, HideInInspector] private string proximityText;

    internal string InspectionId => proximityTextKey;
    public int InspectionPageCount => Mathf.Max(1, inspectionTextKeys?.Length ?? 0);

    internal void ConfigureInspectionPages(string[] pageIds) => inspectionTextKeys = pageIds;

    internal void HideLightFragment()
    {
        if (TryGetComponent(out SpriteRenderer fragment))
            fragment.enabled = false;
    }

    public string GetInspectionText(int page)
    {
        if (inspectionTextKeys == null || inspectionTextKeys.Length == 0)
            return ProximityText;

        return SystemText.Get(inspectionTextKeys[page]);
    }

    public string GetInspectionPageKey(int page) =>
        inspectionTextKeys == null || inspectionTextKeys.Length == 0 ? proximityTextKey : inspectionTextKeys[page];

    public string ProximityText =>
        string.IsNullOrEmpty(proximityTextKey) ? proximityText : SystemText.Get(proximityTextKey);
}
