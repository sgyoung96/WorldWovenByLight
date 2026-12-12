using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class AriMissionTapTarget : Image, IPointerClickHandler, IDragHandler
{
    private const int RequiredTaps = 3;
    private const double MaxTapInterval = 0.5;

    private SpriteRenderer character;
    private Camera worldCamera;
    private Action completeMission;
    private double lastTapTime;
    private int consecutiveTaps;

    internal void Initialize(SpriteRenderer character, Camera worldCamera, Action completeMission)
    {
        this.character = character;
        this.worldCamera = worldCamera;
        this.completeMission = completeMission;
        color = Color.clear;
    }

    public override bool Raycast(Vector2 screenPoint, Camera eventCamera) =>
        character && character.enabled && character.gameObject.activeInHierarchy && worldCamera &&
        character.bounds.IntersectRay(worldCamera.ScreenPointToRay(screenPoint)) &&
        base.Raycast(screenPoint, eventCamera);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        double tapTime = Time.unscaledTimeAsDouble;
        if (tapTime - lastTapTime > MaxTapInterval)
            consecutiveTaps = 0;

        lastTapTime = tapTime;
        if (++consecutiveTaps == RequiredTaps)
        {
            consecutiveTaps = 0;
            completeMission();
        }
    }

    public void OnDrag(PointerEventData eventData) => eventData.eligibleForClick = false;

    protected override void OnDisable()
    {
        consecutiveTaps = 0;
        base.OnDisable();
    }
}
