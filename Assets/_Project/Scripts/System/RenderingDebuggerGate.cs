using UnityEngine;
using UnityEngine.Rendering;

namespace AngleZero.SystemSetup
{
    /// <summary>
    /// Core Gameplay Rework 1-1, Fix A: URP/com.unity.render-pipelines.core ships its own Rendering
    /// Debugger runtime UI, wired up completely independently of this project's own PlayerControls
    /// input actions. <see cref="DebugManager"/>'s own <c>enableRuntimeUI</c> defaults to true, and
    /// its internal <c>DebugUpdater.RuntimeInit()</c> ([RuntimeInitializeOnLoadMethod(AfterSceneLoad)])
    /// arms a package-default Input System composite toggle -- gamepad rightStickPress+leftStickPress,
    /// or keyboard leftCtrl+backspace (see DebugManager.Input.cs's own k_EnableDebug binding) --
    /// entirely separately from any of this project's Fire/Peek/Drone/BreachItem/Plant actions. That
    /// composite has no relationship to this project's own Breach binding (&lt;Gamepad&gt;/leftTrigger);
    /// the two simply happen to both be gamepad presses a player's hand can produce in the same
    /// moment while reaching for Breach, especially via an on-screen touch layout where a finger can
    /// brush the physical stick-click region.
    ///
    /// The officially supported way to fully disable this (per DebugManager.UIState.cs's own
    /// enableRuntimeUI XML doc: "there will be no overhead from debug GameObjects or runtime
    /// initialization") is this single property. Setting it here, at
    /// RuntimeInitializeLoadType.SubsystemRegistration -- a phase that runs before Unity even loads
    /// the first Scene, and therefore strictly before DebugUpdater's own AfterSceneLoad check -- means
    /// DebugUpdater.RuntimeInit() observes enableRuntimeUI already false and never arms the composite
    /// toggle or creates the runtime debug window at all, in every Scene load, in both the Editor and
    /// any build (Development or not). No URP/core package source is modified; this project's own
    /// PlayerControls.inputactions, EventSystem, and HUD are untouched.
    /// </summary>
    public static class RenderingDebuggerGate
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void DisableRuntimeUI()
        {
            DebugManager.instance.enableRuntimeUI = false;
        }
    }
}
