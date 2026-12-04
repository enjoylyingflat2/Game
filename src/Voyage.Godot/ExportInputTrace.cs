using System;
using System.Linq;
using Godot;

namespace Voyage.Presentation;

/// <summary>
/// Release test telemetry is opt-in, read-only, and emits no input or game commands.
/// </summary>
static class ExportInputTrace
{
    static readonly bool enabled=OS.GetCmdlineUserArgs().Contains("--export-input-trace",StringComparer.Ordinal);
    public static async void Hits(Control owner,params Control[] controls)
    {
        if(!enabled)return;
        var tree=owner.GetTree();
        for(int i=0;i<3;i++)
        {
            if(!GodotObject.IsInstanceValid(owner)||!owner.IsInsideTree())return;
            await owner.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
        foreach(var control in controls)
        {
            if(!GodotObject.IsInstanceValid(control)||!control.IsVisibleInTree()||control is Button {Disabled:true})continue;
            // Real X11 inputs use client pixels, not coordinates in the scaled game canvas.
            var window=control.GetWindow();
            Vector2 p=control.GetScreenTransform()*(control.Size*.5f)-(Vector2)window.Position;
            GD.Print($"EXPORT_HIT {control.Name} {(int)Math.Round(p.X)} {(int)Math.Round(p.Y)}");
        }
    }
    public static void Pick(string scope,string cargo)
    {
        if(enabled)GD.Print($"EXPORT_PICK {scope} {cargo}");
    }
}
