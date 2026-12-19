using System;
using System.Collections.Generic;
using System.Linq;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class ClueGrid : Component
{
    private sealed record Header(int Column, string Name);

    public Prop<BoardGrid?> Grid { get; set; } = default(BoardGrid?);

    public Prop<ClueRef?> Selected { get; set; } = default(ClueRef?);

    public Prop<bool> Selectable { get; set; } = false;

    public Action<ClueRef>? OnPick { get; set; }

    protected override Node Build() =>
        Div(Classes(() => "grid", () => Selectable.Value ? "selectable" : null),
            Style(() => $"--columns: {Columns}; --rows: {Rows}"),
            EachInPlace(() => Headers, h => h.Column, header =>
                Div(Class("grid-category"), Style(() => $"--c: {header().Column}"), Text(() => header().Name))),
            EachInPlace(() => Cells, c => c.Ref, Cell));

    private Element Cell(Func<CellView> cell) =>
        Button(Type("button"),
            Classes(() => "grid-cell", () => CellState(cell())),
            Style(() => $"--c: {cell().Ref.Category}; --r: {cell().Ref.Row}"),
            Disabled(() => !CanPick(cell())),
            OnClick(() => OnPick?.Invoke(cell().Ref)),
            Text(() => cell().Used && !IsSelected(cell()) ? "" : GameViewExtensions.Dollars(cell().Value)));

    private int Columns => Grid.Value?.Categories.Count ?? 0;

    private int Rows => Grid.Value?.Categories.Max(c => c.Cells.Count) ?? 0;

    private IReadOnlyList<Header> Headers => Grid.Value?.Categories.Select((c, i) => new Header(i, c.Name)).ToList() ?? [];

    private IReadOnlyList<CellView> Cells => Grid.Value?.Categories.SelectMany(c => c.Cells).ToList() ?? [];

    private bool IsSelected(CellView cell) => Selected.Value == cell.Ref;

    private bool CanPick(CellView cell) => Selectable.Value && !cell.Used;

    private string CellState(CellView cell) =>
        IsSelected(cell) ? "selected" : cell.Used ? "used" : Selectable.Value ? "pickable" : "";
}
