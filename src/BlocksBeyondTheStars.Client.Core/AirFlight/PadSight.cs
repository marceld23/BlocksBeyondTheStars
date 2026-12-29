// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What a landing pad is to this pilot. Each has a frame and a sign of its own.</summary>
public enum PadLook : byte
{
    Free,
    Taken,
    Locked,
    Own,
}

/// <summary>Names a landing pad of one body: an old pad by its number, a base's pad by its cell.</summary>
public readonly record struct LandingPadRef
{
    private LandingPadRef(bool isBase, int index, int x, int y, int z)
    {
        IsBase = isBase;
        Index = index;
        CellX = x;
        CellY = y;
        CellZ = z;
    }

    public bool IsBase { get; }

    /// <summary>The number of an old pad, -1 for a base's.</summary>
    public int Index { get; }

    public int CellX { get; }

    public int CellY { get; }

    public int CellZ { get; }

    public static LandingPadRef Old(int index) => new LandingPadRef(false, index, 0, 0, 0);

    public static LandingPadRef Base(int x, int y, int z) => new LandingPadRef(true, -1, x, y, z);

    public static LandingPadRef Of(NetLandingPad pad) => pad.Base ? Base(pad.CellX, pad.CellY, pad.CellZ) : Old(pad.Index);
}

/// <summary>One mark on the pilot's screen: a pad, or a whole base while its pads are too far away to tell apart.</summary>
public sealed class PadMark
{
    internal PadMark(NetLandingPad pad, float x, float z, float dx, float dz, bool wholeBase)
    {
        Pad = pad;
        X = x;
        Z = z;
        DX = dx;
        DZ = dz;
        Distance = MathF.Sqrt(dx * dx + dz * dz);
        WholeBase = wholeBase;
        Look = PadSight.LookOf(pad);
    }

    /// <summary>The pad; of a whole base the one the ship would land on.</summary>
    public NetLandingPad Pad { get; }

    /// <summary>Where the mark stands on the canonical map.</summary>
    public float X { get; }

    public float Z { get; }

    /// <summary>The way there from the ship, the short way round the world (blocks).</summary>
    public float DX { get; }

    public float DZ { get; }

    public float Distance { get; }

    public PadLook Look { get; }

    /// <summary>The mark stands for all pads of a base and carries the base's name.</summary>
    public bool WholeBase { get; }

    /// <summary>The pilot chose this pad.</summary>
    public bool Selected { get; internal set; }

    /// <summary>The pad the ship lands on when the pilot chose none.</summary>
    public bool Nearest { get; internal set; }

    public LandingPadRef Ref => LandingPadRef.Of(Pad);

    /// <summary>A ship of this pilot may land there now.</summary>
    public bool Landable => Look is PadLook.Free or PadLook.Own;
}

/// <summary>
/// The landing pads a pilot over a planet sees (#4797): the nearest ones as far as the land is finished, which of them the pilot
/// chose, and which one is meant without a choice. A choice stays when the ship leaves the pad behind, and ends when the pad
/// disappears from the server's list.
/// </summary>
public sealed class PadSight
{
    /// <summary>No mark farther away than this (blocks).</summary>
    public const float MaxRange = 1200f;

    /// <summary>So many marks at once.</summary>
    public const int MostMarks = 8;

    /// <summary>The pads of a base are one mark from farther away than this.</summary>
    public const float WholeBaseFrom = 150f;

    private readonly List<PadMark> _inRange = new List<PadMark>();
    private readonly List<PadMark> _marks = new List<PadMark>();
    private readonly List<LandingPadRef> _offered = new List<LandingPadRef>(); // by the key, since the last time nothing was chosen
    private LandingPadRef? _chosen;

    /// <summary>The nearest first; a chosen pad out of range is the last one.</summary>
    public IReadOnlyList<PadMark> Marks => _marks;

    /// <summary>The pad the pilot chose, null without a choice.</summary>
    public PadMark? Selected { get; private set; }

    /// <summary>The nearest pad in sight a ship may land on.</summary>
    public PadMark? Nearest { get; private set; }

    /// <summary>What a pad is to the player it was sent to.</summary>
    public static PadLook LookOf(NetLandingPad pad)
        => pad.Mine ? PadLook.Own
            : pad.Locked || pad.Lava ? PadLook.Locked
            : pad.Occupied || pad.BuiltOver ? PadLook.Taken
            : pad.Base && !pad.City && pad.Relation == NetBase.RelationOwn ? PadLook.Own
            : PadLook.Free;

    /// <summary>Looks around from (x, z).</summary>
    /// <param name="pads">The server's list of this body, null while there is none.</param>
    /// <param name="finishedRadius">As far as the land is drawn completely.</param>
    public void Update(NetLandingPad[]? pads, float x, float z, float finishedRadius, int circumference)
    {
        _inRange.Clear();
        _marks.Clear();
        Selected = Nearest = null;
        if (pads == null)
        {
            return; // the choice waits for the list
        }

        float range = Math.Min(finishedRadius, MaxRange);
        foreach (var pad in pads)
        {
            if (!pad.Base)
            {
                See(MarkAt(pad, pad.X + 0.5f, pad.Z + 0.5f, x, z, circumference, false), range);
            }
        }

        foreach (var home in BasePadView.GroupByBase(pads))
        {
            SeeBase(home, x, z, range, circumference);
        }

        if (Selected == null)
        {
            _chosen = null;
        }

        _inRange.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        for (int i = 0; i < Math.Min(MostMarks, _inRange.Count); i++)
        {
            _marks.Add(_inRange[i]);
        }

        Nearest = _inRange.Find(static m => m.Landable);
        if (Nearest != null)
        {
            Nearest.Nearest = true;
            Keep(Nearest);
        }

        if (Selected != null)
        {
            Keep(Selected);
        }
    }

    /// <summary>The next pad a ship may land on: first the one most ahead, then from near to far, then none.</summary>
    /// <param name="viewYaw">Where the pilot looks (degrees, 0 = +Z).</param>
    public void SelectNext(float viewYaw)
    {
        if (Selected == null)
        {
            _offered.Clear();
        }

        PadMark? next = null;
        float best = float.MaxValue;
        foreach (var mark in _inRange)
        {
            if (!mark.Landable || _offered.Contains(mark.Ref) || ReferenceEquals(mark, Selected))
            {
                continue;
            }

            float order = _offered.Count == 0 ? AngleTo(mark, viewYaw) : mark.Distance;
            if (order < best)
            {
                best = order;
                next = mark;
            }
        }

        if (next == null)
        {
            Clear();
            return;
        }

        _offered.Add(next.Ref);
        Choose(next);
    }

    /// <summary>The pad chosen in the pad list; it need not be in sight.</summary>
    public void Select(LandingPadRef pad)
    {
        Clear();
        _chosen = pad;
        _offered.Add(pad);
        foreach (var mark in _inRange)
        {
            if (mark.Ref == pad)
            {
                Choose(mark);
            }
        }
    }

    /// <summary>No pad is chosen any more.</summary>
    public void Clear()
    {
        if (Selected != null)
        {
            Selected.Selected = false;
        }

        Selected = null;
        _chosen = null;
        _offered.Clear();
    }

    private void Choose(PadMark mark)
    {
        if (Selected != null)
        {
            Selected.Selected = false;
        }

        _chosen = mark.Ref;
        Selected = mark;
        mark.Selected = true;
        Keep(mark);
    }

    private void SeeBase(BasePadView.Group home, float x, float z, float range, int circumference)
    {
        var lead = home.Pads[0];
        foreach (var pad in home.Pads)
        {
            if (_chosen == LandingPadRef.Of(pad))
            {
                lead = pad;
                break;
            }

            bool better = Rank(pad) < Rank(lead);
            lead = better ? pad : lead;
        }

        var whole = MarkAt(lead, home.BaseX + 0.5f, home.BaseZ + 0.5f, x, z, circumference, true);
        if (whole.Distance > WholeBaseFrom && home.Pads.Count > 1)
        {
            See(whole, range);
            return;
        }

        foreach (var pad in home.Pads)
        {
            See(MarkAt(pad, pad.CellX + 0.5f, pad.CellZ + 0.5f, x, z, circumference, false), range);
        }
    }

    // The own ship's pad first, then one that is open.
    private static int Rank(NetLandingPad pad) => pad.Mine ? 0 : LookOf(pad) is PadLook.Free or PadLook.Own ? 1 : 2;

    private void See(PadMark mark, float range)
    {
        if (_chosen == mark.Ref)
        {
            mark.Selected = true;
            Selected = mark;
        }

        if (mark.Distance <= range)
        {
            _inRange.Add(mark);
        }
    }

    // Marks that have to show take the place of the farthest others.
    private void Keep(PadMark mark)
    {
        if (_marks.Contains(mark))
        {
            return;
        }

        if (_marks.Count >= MostMarks)
        {
            int last = _marks.FindLastIndex(static m => !m.Selected && !m.Nearest);
            _marks.RemoveAt(last >= 0 ? last : _marks.Count - 1);
        }

        _marks.Add(mark);
    }

    private static PadMark MarkAt(NetLandingPad pad, float px, float pz, float x, float z, int circumference, bool wholeBase)
        => new PadMark(pad, px, pz, WayX(px - x, circumference), WayZ(pz - z, circumference), wholeBase);

    /// <summary>The short way round the world in x.</summary>
    internal static float WayX(float dx, int circumference)
        => circumference > 0 ? (float)WorldConstants.WrapDeltaX((double)dx, circumference) : dx;

    /// <summary>The short way over the seam in z.</summary>
    internal static float WayZ(float dz, int circumference)
        => circumference > 0 ? (float)WorldConstants.WrapDeltaZ((double)dz, circumference) : dz;

    private static float AngleTo(PadMark mark, float viewYaw)
        => Math.Abs(LandingApproach.TurnTo(viewYaw, LandingApproach.YawOf(mark.DX, mark.DZ)));
}
