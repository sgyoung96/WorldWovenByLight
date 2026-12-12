using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class AriMissionTapTarget : Image, IPointerClickHandler, IDragHandler
{
    private readonly EasterEggTapSequence missionTaps = new();
    private SpriteRenderer character;
    private Camera worldCamera;
    private Action completeMission;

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
        if (eventData.button == PointerEventData.InputButton.Left && missionTaps.RegisterTap())
            completeMission();
    }

    public void OnDrag(PointerEventData eventData) => eventData.eligibleForClick = false;

    protected override void OnDisable()
    {
        missionTaps.Reset();
        base.OnDisable();
    }
}
