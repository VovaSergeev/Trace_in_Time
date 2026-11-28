using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

internal readonly struct WorldPointer
{
    private static readonly List<RaycastResult> UiHits = new();
    private static PointerEventData uiPointer;
    private static EventSystem uiEventSystem;

    public readonly Vector2 Position;
    public readonly Vector2 Delta;
    public readonly float Scroll;
    public readonly bool Pressed, Released, LeftHeld, AlternateHeld;

    public WorldPointer(Vector2 position, Vector2 delta, float scroll, bool pressed, bool released,
        bool leftHeld, bool alternateHeld)
    {
        Position = position;
        Delta = delta;
        Scroll = scroll;
        Pressed = pressed;
        Released = released;
        LeftHeld = leftHeld;
        AlternateHeld = alternateHeld;
    }

    public static bool TryRead(out WorldPointer pointer)
    {
        pointer = default;
        if (!Application.isFocused)
            return false;

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null)
            return false;

        pointer = new WorldPointer(mouse.position.ReadValue(), mouse.delta.ReadValue(),
            mouse.scroll.ReadValue().y / 120f, mouse.leftButton.wasPressedThisFrame,
            mouse.leftButton.wasReleasedThisFrame, mouse.leftButton.isPressed,
            mouse.rightButton.isPressed || mouse.middleButton.isPressed);
        return true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        pointer = new WorldPointer(Input.mousePosition, Vector2.zero, Input.mouseScrollDelta.y,
            Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0), Input.GetMouseButton(0),
            Input.GetMouseButton(1) || Input.GetMouseButton(2));
        return true;
#else
        return false;
#endif
    }

    public static bool IsOverUi(Vector2 position)
    {
        var events = EventSystem.current;
        if (events == null)
            return false;


        if (uiPointer == null || uiEventSystem != events)
        {
            uiEventSystem = events;
            uiPointer = new PointerEventData(events);
        }

        uiPointer.position = position;
        events.RaycastAll(uiPointer, UiHits);
        bool hitUi = false;
        foreach (var hit in UiHits)
        {
            if (hit.module is GraphicRaycaster)
            {
                hitUi = true;
                break;
            }
        }
        UiHits.Clear();
        return hitUi;
    }
}

internal struct WorldClickGesture
{
    private const float DragThreshold = 6f;
    private Vector2 start;
    private bool pending;

    public void Cancel() => pending = false;

    public bool Update(WorldPointer pointer, bool blocked)
    {
        if (blocked || pointer.AlternateHeld)
        {
            Cancel();
            return false;
        }

        if (pointer.Pressed)
        {
            start = pointer.Position;
            pending = true;
        }

        if (!pending)
            return false;

        if ((pointer.Position - start).sqrMagnitude > DragThreshold * DragThreshold)
        {
            Cancel();
            return false;
        }

        if (!pointer.Released)
            return false;

        Cancel();
        return true;
    }
}