using System;
using Godot;
using Voyage.Core;

namespace Voyage.Presentation;

/// <summary>Presentation and input only. The simulation owns every transition and price.</summary>
public partial class FirstVoyageView : Control
{
    private static readonly string[] Stages = ["quotes", "cargo", "departure", "encounter", "reroute", "arrival", "settlement"];
    private static readonly string[] Captions = ["舊價", "配貨", "出港", "遇船", "航向", "入港", "結算"];
    private FirstVoyage _trip = null!;
    private VBoxContainer _orders = null!;
    private Label _heading = null!, _dispatch = null!;
    private readonly Label[] _stamps = new Label[Stages.Length];

    public override void _Ready()
    {
        _orders = GetNode<VBoxContainer>("%Orders");
        _heading = GetNode<Label>("%Heading");
        _dispatch = GetNode<Label>("%Dispatch");
        var bar = GetNode<HBoxContainer>("%Stages");
        var font = _heading.GetThemeFont("font");
        for (var i = 0; i < _stamps.Length; i++)
        {
            var label = new Label { Text = $"{i + 1:D2}  {Captions[i]}", HorizontalAlignment = HorizontalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill };
            label.AddThemeFontOverride("font", font);
            label.AddThemeFontSizeOverride("font_size", 15);
            bar.AddChild(label);
            _stamps[i] = label;
        }
        try { Restart(); }
        catch (Exception e)
        {
            SetMeta("stage_id", "error");
            _heading.Text = "無法開啟航海簿";
            _dispatch.Text = $"請確認遊戲資料與版本。\n{e.Message}";
            GD.PushError(e.ToString());
        }
    }

    private void Restart()
    {
        _trip = new FirstVoyage(WorldResources.DefaultJson());
        Refresh();
    }

    private void Refresh()
    {
        _heading.Text = _trip.Title;
        _dispatch.Text = _trip.Summary;
        ((ScrollContainer)_dispatch.GetParent()).ScrollVertical = 0;
        SetMeta("stage_id", _trip.StageId);
        SetMeta("finished", _trip.Finished);
        var stage = Array.IndexOf(Stages, _trip.StageId);
        for (var i = 0; i < _stamps.Length; i++)
            _stamps[i].AddThemeColorOverride("font_color", i == stage ? new Color("#ffcc7a") :
                i < stage ? new Color("#8dd4c0") : new Color("#94a4a7"));

        foreach (var old in _orders.GetChildren())
        {
            _orders.RemoveChild(old);
            old.QueueFree();
        }
        var actions = _trip.Finished ? new[] { "重開首航" } : _trip.Actions;
        for (var i = 0; i < actions.Length; i++)
        {
            int choice = i;
            var button = new Button { Name = $"Action{i}", Text = actions[i], CustomMinimumSize = new Vector2(0, 42),
                FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
            button.AddThemeFontOverride("font", _heading.GetThemeFont("font"));
            button.AddThemeFontSizeOverride("font_size", 17);
            button.Pressed += () => { if (_trip.Finished) Restart(); else { _trip.Choose(choice); Refresh(); } };
            _orders.AddChild(button);
            if (i == 0) button.GrabFocus();
        }
    }
}
