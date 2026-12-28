using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Host.Input;
using Meitou.Game.Ui;
using Meitou.Game.Ui.Hud;
using Meitou.Modding;
using Meitou.Simulation;

namespace BuildableRoads;

/// <summary>
/// The Roads panel, the clicks on the ground, the outline of the road being drawn, and a console command that does all the panel does, for the
/// Faithful interface, which shows no such panel.
/// </summary>
public sealed class RoadUi : IUiExtension
{
    const string Panel = "roads", Outline = "road-outline", Command = "road";
    const string Usage = "[on|off|path|street|main|straight|curved|locked|build|undo|draw|remove]";
    const float Width = 300, Height = 236;
    /// <summary>The distance between two dots of the outline on the ground, and the most dots drawn.</summary>
    const float DotEvery = 25;
    const int MostDots = 1500;

    static readonly Vector4 Good = new(1, 0.85f, 0.45f, 0.95f), Bad = new(1, 0.3f, 0.2f, 0.95f);

    readonly ModContext _context;
    readonly RoadTool _tool = new();
    readonly RoadPainter _painter;
    readonly List<Vector2> _dots = [];
    Vector4 _dotColour = Good;
    UiRect _panelAt;
    Vector2? _click;
    bool _rightHeld, _panelOpen;
    int _world = -1;

    public string Id => BuildableRoadsMod.Id;

    public RoadUi(ModContext context)
    {
        _context = context;
        _painter = new RoadPainter(context.Maps);
        context.AddUi(this);
        context.AddKeyAction("roads", "Build roads", _ => Toggle(), Key.N);
        context.AddWorldPress(press =>
        {
            if (!_tool.On) return false;

            _click = press.Pixel;
            return true;
        });
        context.MeitouUi.AddPanel(Panel, new MeitouPanelOptions("Roads", Width, Height), DrawPanel);
        context.MeitouUi.AddNavButton(Panel, "Roads", _ => _tool.On, _ => Toggle(), "Build roads in your outpost");
        var bare = new MeitouDockOptions("Road outline", 200, 40, HudAnchor.TopLeft, OffsetX: 0, OffsetY: 0)
        {
            Bare = () => true,
            Measure = c => _tool.On && _dots.Count > 0 ? new Vector2(c.ViewportWidth, c.ViewportHeight) / MathF.Max(c.Scale, 0.1f) : null,
        };
        context.MeitouUi.AddHudDock(Outline, bare, DrawOutline);
        context.AddConsoleCommand(Command, Usage, "Builds roads in your outposts: on, then right-click the ground, then build.", c => Console(c.Arguments, c.Snapshot));
        context.AddFrame(Frame);
    }

    public void Register(UiRegistration registration) => registration.AddKeyInput(input =>
    {
        if (!_tool.On || !input.Cancel) return false;

        _tool.Cancel();
        if (!_tool.On) Hide();
        return true;
    });

    void Toggle()
    {
        if (_tool.On) Hide();
        else Show();
    }

    void Show()
    {
        _tool.Open();
        _panelOpen = _context.Interface.OpenWindow(Panel);
    }

    void Hide()
    {
        _tool.Close();
        _dots.Clear();
        _click = null;
        _panelOpen = false;
        _context.Interface.CloseWindow(Panel);
    }

    void Give(SimCommand? order)
    {
        if (order is not null) _context.Enqueue(order);
    }

    #region Each frame

    void Frame(ModFrame frame)
    {
        if (frame.WorldNumber != _world)
        {
            _world = frame.WorldNumber;
            _painter.Forget();
            if (_tool.On) Hide();
        }

        try
        {
            _painter.Update(frame.Snapshot.Extra<RoadsView>());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _context.Log($"the roads are not painted: {e}");
            frame.Notify("The roads could not be painted: the game's ground map could not be read", true);
        }

        bool right = frame.Held(MouseButton.Right), pressed = right && !_rightHeld;
        _rightHeld = right;
        if (!_tool.On) return;

        // The panel's own cross, another thing that uses the right button, or no interface at all.
        if (_panelOpen && !_context.Interface.IsWindowOpen(Panel) || frame.BuildModeActive || !frame.UiVisible)
        {
            Hide();
            return;
        }

        // With nobody selected the game offers no press on the ground, as there is nobody to send.
        if (pressed && frame.Selected.Count == 0 && !frame.ModalOpen && !OverPanel(frame.Pointer)) _click = frame.Pointer;
        if (_click is { } at)
        {
            _click = null;
            if (frame.MovePoint(at) is { } ground)
            {
                var (problem, order) = _tool.Click(_tool.Removing ? ground : Locked(frame, ground), frame.Snapshot);
                if (problem is not null) frame.Notify(problem, true);
                Give(order is null ? null : order with { Tick = frame.Tick });
            }
        }

        FindDots(frame);
    }

    bool OverPanel(Vector2 at) => _panelOpen && at.X >= _panelAt.X && at.X <= _panelAt.X + _panelAt.Width && at.Y >= _panelAt.Y && at.Y <= _panelAt.Y + _panelAt.Height;

    /// <summary>Where the outline's dots are on the screen: of the road to the pointer, or of the road a click would take away.</summary>
    void FindDots(ModFrame frame)
    {
        _dots.Clear();
        var pointer = OverPanel(frame.Pointer) ? null : frame.MovePoint(frame.Pointer);
        if (_tool.Removing)
        {
            if (pointer is { } at && frame.Snapshot.Extra<RoadsView>() is { } view && RoadTool.RoadAt(at, view, frame.Snapshot.Viewer.FactionId) is { } road)
                AddEdges(frame, road.Line, road.Half);
            _dotColour = Bad;
            return;
        }

        if (pointer is { } raw) pointer = Locked(frame, raw);
        List<Vector3> points = [.. _tool.Points];
        if (pointer is { } next) points.Add(next);
        _dotColour = pointer is { } here && !RoadTool.Allowed(here, frame.Snapshot) ? Bad : Good;
        AddEdges(frame, RoadShape.Line(points, _tool.Curved), _tool.Kind.Width() / 2);
        foreach (var point in _tool.Points) Add(frame, point);
    }

    /// <summary>Where the tool's lock puts a point of the ground, at the height of the ground there.</summary>
    Vector3 Locked(ModFrame frame, Vector3 at)
    {
        var locked = _tool.Lock(at, frame.Snapshot.Extra<RoadsView>(), frame.Snapshot.Viewer.FactionId);
        if (locked == at) return at;

        // The game tells the ground only under a pixel, so this closes in on it. The height matters to the outline alone.
        for (int i = 0; i < 4 && frame.Project(locked) is { } pixel && frame.MovePoint(pixel) is { } ground; i++) locked.Y = ground.Y;
        return locked;
    }

    void AddEdges(ModFrame frame, IReadOnlyList<Vector3> line, float half)
    {
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector3 from = line[i], along = line[i + 1] - from;
            var side = new Vector2(-along.Z, along.X);
            if (side.Length() < 0.01f) continue;

            side = Vector2.Normalize(side) * half;
            var across = new Vector3(side.X, 0, side.Y);
            int parts = Math.Max(1, (int)(along.Length() / DotEvery));
            for (int k = 0; k < parts; k++)
            {
                var at = from + along * (k / (float)parts);
                Add(frame, at + across);
                Add(frame, at - across);
            }
        }
    }

    void Add(ModFrame frame, Vector3 at)
    {
        if (_dots.Count < MostDots && frame.Project(at) is { } pixel && !OverPanel(pixel)) _dots.Add(pixel);
    }

    void DrawOutline(MeitouHudContext context, IMeitouCanvas ui, UiRect rect)
    {
        float size = 4 * ui.Scale;
        foreach (var dot in _dots) ui.Fill(new UiRect(dot.X - size / 2, dot.Y - size / 2, size, size), _dotColour);
    }

    #endregion

    #region Panel and console

    void DrawPanel(MeitouHudContext context, IMeitouCanvas ui, UiRect rect)
    {
        _panelAt = rect;
        float s = ui.Scale, pad = 10 * s, gap = 6 * s, row = 28 * s, y = rect.Y + pad;

        UiRect Cell(int column, int of)
        {
            float width = (rect.Width - 2 * pad - (of - 1) * gap) / of;
            return new UiRect(rect.X + pad + column * (width + gap), y, width, row);
        }

        if (ui.Button("path", Cell(0, 3), "Path 5 m", _tool.Kind == RoadKind.Path)) _tool.Kind = RoadKind.Path;
        if (ui.Button("street", Cell(1, 3), "Street 7 m", _tool.Kind == RoadKind.Street)) _tool.Kind = RoadKind.Street;
        if (ui.Button("main", Cell(2, 3), "Main 10 m", _tool.Kind == RoadKind.Main)) _tool.Kind = RoadKind.Main;
        y += row + gap;
        if (ui.Button("straight", Cell(0, 3), "Straight", _tool.Form == RoadForm.Straight)) _tool.Form = RoadForm.Straight;
        if (ui.Button("curved", Cell(1, 3), "Curved", _tool.Curved, tooltip: "Rounds the corners. Needs three points or more.")) _tool.Form = RoadForm.Curved;
        if (ui.Button("locked", Cell(2, 3), "Locked", _tool.Form == RoadForm.Locked,
            tooltip: "Goes dead straight on or turns 90 degrees. Lines up with the road it starts on.")) _tool.Form = RoadForm.Locked;
        y += row + gap;
        if (ui.Button("draw", Cell(0, 2), "Draw", !_tool.Removing)) _tool.Remove(false);
        if (ui.Button("remove", Cell(1, 2), "Remove", _tool.Removing, danger: true)) _tool.Remove(true);
        y += row + 2 * gap;

        string[] help = _tool.Removing
            ? ["Right-click a road to remove it.", "The one a click removes is outlined in red."]
            : [$"Right-click the ground to place points: {_tool.Points.Count}", _tool.CanBuild ? "Press Build, or add more points."
                : _tool.Form == RoadForm.Locked && _tool.Points.Count == 0 ? "Start on a road to line up with it." : "Two are enough for a road."];
        foreach (string line in help)
        {
            ui.Text(ui.FitText(line, rect.Width - 2 * pad), rect.X + pad, y);
            y += 17 * s;
        }

        y += gap;
        if (_tool.Removing) return;

        if (ui.Button("build", Cell(0, 2), "Build", disabled: !_tool.CanBuild)) Give(_tool.Build(context.Snapshot.Tick));
        if (ui.Button("undo", Cell(1, 2), "Undo point", disabled: _tool.Points.Count == 0)) _tool.Undo();
    }

    string Console(IReadOnlyList<string> words, WorldSnapshot snapshot)
    {
        if (words.Count > 1) return $"{Command} {Usage}";

        switch (words.Count == 0 ? "" : words[0].ToLowerInvariant())
        {
            case "": break;
            case "on": Show(); break;
            case "off": Hide(); break;
            case "path": _tool.Kind = RoadKind.Path; break;
            case "street": _tool.Kind = RoadKind.Street; break;
            case "main": _tool.Kind = RoadKind.Main; break;
            case "straight": _tool.Form = RoadForm.Straight; break;
            case "curved": _tool.Form = RoadForm.Curved; break;
            case "locked": _tool.Form = RoadForm.Locked; break;
            case "undo": _tool.Undo(); break;
            case "draw": _tool.Remove(false); break;
            case "remove": Show(); _tool.Remove(true); break;
            case "build":
                if (!_tool.CanBuild) return "Right-click at least two points on the ground first.";
                Give(_tool.Build(snapshot.Tick));
                return "Built.";
            default: return $"{Command} {Usage}";
        }

        return !_tool.On ? "Roads: off."
            : _tool.Removing ? "Roads: right-click a road to remove it."
            : $"Roads: {_tool.Kind}, {_tool.Form}, {_tool.Points.Count} points. Right-click the ground to add one, then: {Command} build";
    }

    #endregion
}
