// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>Where a landing out of the air stands.</summary>
public enum LandingPhase : byte
{
    None,

    /// <summary>The server looks for a place, or asks whether the pad is free. The pilot still flies.</summary>
    Asking,

    /// <summary>The ship flies to its place by itself.</summary>
    Flying,

    /// <summary>The ship hangs over its place; the server is asked to put it down. Nobody can call that off any more.</summary>
    Asked,
}

/// <summary>What an answer, or the lack of one, means for the ship.</summary>
public enum LandingNewsKind : byte
{
    /// <summary>Nothing changes.</summary>
    None,

    /// <summary>There is a place, or another one than before: fly to <see cref="LandingRun.Rest"/>.</summary>
    Way,

    /// <summary>The landing is over and the pilot flies on.</summary>
    Over,
}

/// <summary>News of a landing, with what the player is told: a server text, or a text key of the client.</summary>
public readonly struct LandingNews
{
    private readonly string? _serverText;
    private readonly string? _textKey;

    public LandingNews(LandingNewsKind kind, string serverText = "", string textKey = "")
    {
        Kind = kind;
        _serverText = serverText;
        _textKey = textKey;
    }

    public LandingNewsKind Kind { get; }

    public string ServerText => _serverText ?? string.Empty;

    public string TextKey => _textKey ?? string.Empty;
}

/// <summary>
/// The conversation of a landing (#4795, #4797): asks for a place on open ground or for a pad, keeps it while the ship flies
/// there, asks to be put down, and understands every answer the server may give at any moment — another place, a no, a lost
/// reservation — as well as none at all. Whatever happens, it ends or goes on by itself; a pilot never waits longer than
/// <see cref="AnswerSeconds"/>. It knows nothing of the flying (<see cref="LandingApproach"/>).
/// </summary>
public sealed class LandingRun
{
    /// <summary>After this long the pilot reads that a place is looked for.</summary>
    public const float SearchingAfter = 0.5f;

    /// <summary>A server that says nothing for this long will not answer any more. Its own search takes ten seconds at most.</summary>
    public const float AnswerSeconds = 15f;

    /// <summary>So often the server may send the ship to the same place again before the pilot gets it back.</summary>
    public const int MostTries = 4;

    /// <summary>The key of the text for an answer that never came.</summary>
    public const string NoAnswerKey = "ui.air.no_answer";

    private const float SamePlace = 0.05f;

    private readonly NetworkClient _network;
    private float _sinceRenewed;
    private int _tries;
    private bool _paused; // since this phase began

    public LandingRun(NetworkClient network) => _network = network;

    public LandingPhase Phase { get; private set; }

    public bool Active => Phase != LandingPhase.None;

    /// <summary>The pilot can break it off.</summary>
    public bool CanCancel => Phase is LandingPhase.Asking or LandingPhase.Flying;

    /// <summary>Seconds in this phase.</summary>
    public float Waited { get; private set; }

    /// <summary>The pad this landing leads to, null on open ground.</summary>
    public LandingPadRef? Pad { get; private set; }

    /// <summary>The place of the ship at rest, on the canonical map.</summary>
    public (float X, float Y, float Z) Rest { get; private set; }

    /// <summary>Land on open ground near this column. An older landing gives way, unless the ship is being put down already.</summary>
    public bool AskSpot(float x, float z)
    {
        if (!Begin(null))
        {
            return false;
        }

        _network.SendLandHere(x, z, touchDown: false);
        return true;
    }

    /// <summary>Land on a pad.</summary>
    public bool AskPad(LandingPadRef pad)
    {
        if (!Begin(pad))
        {
            return false;
        }

        SendPad(PadApproachKinds.Reserve);
        return true;
    }

    /// <summary>The ship hangs over its place: put it down.</summary>
    public void AskTouchDown()
    {
        if (Phase != LandingPhase.Flying)
        {
            return;
        }

        Enter(LandingPhase.Asked);
        SendTouchDown();
    }

    /// <summary>Every frame: whether the world stands still. A server in a pause drops what it hears, and it may be in one a moment
    /// before the client knows; so the wish to be put down is said once more after a pause. The server may hear it twice.</summary>
    public void HearPause(bool paused)
    {
        if (_paused && !paused && Phase == LandingPhase.Asked)
        {
            SendTouchDown();
        }

        _paused = paused;
    }

    private void SendTouchDown()
    {
        if (Pad != null)
        {
            SendPad(PadApproachKinds.TouchDown);
        }
        else
        {
            _network.SendLandHere(Rest.X, Rest.Z, touchDown: true);
        }
    }

    /// <summary>The pilot takes over again.</summary>
    public void Cancel()
    {
        if (Active)
        {
            _network.SendCancelLanding();
            Drop();
        }
    }

    /// <summary>Forgets the landing without a word to the server: the flight is over, or the world is another one.</summary>
    public void Drop()
    {
        Enter(LandingPhase.None);
        Pad = null;
        _tries = 0;
    }

    /// <summary>The server set the ship somewhere else: the way begins once more from there.</summary>
    public void FlyAgain()
    {
        if (Phase == LandingPhase.Asked)
        {
            Enter(LandingPhase.Flying);
        }
    }

    /// <summary>The time that passes while the ship asks, flies and waits.</summary>
    /// <param name="mayRenew">False on the last blocks: the answer to a renewal must not cross the wish to be put down.</param>
    public LandingNews Tick(float dt, bool mayRenew)
    {
        Waited += dt;
        if (Phase is LandingPhase.Asking or LandingPhase.Asked && Waited >= AnswerSeconds)
        {
            Cancel();
            return new LandingNews(LandingNewsKind.Over, textKey: NoAnswerKey);
        }

        _sinceRenewed += dt;
        if (Phase == LandingPhase.Flying && mayRenew && _sinceRenewed >= AtmosphereFlightRules.ReservationRenewSeconds)
        {
            _sinceRenewed = 0f;
            if (Pad != null)
            {
                SendPad(PadApproachKinds.Reserve);
            }
            else
            {
                _network.SendLandHere(Rest.X, Rest.Z, touchDown: false);
            }
        }

        return default;
    }

    /// <summary>The answer to "land here".</summary>
    public LandingNews OnGuide(LandingGuide guide)
    {
        if (!Active || Pad != null)
        {
            return default; // too late: the pilot has flown on or chosen a pad since
        }

        switch (guide.Kind)
        {
            case LandingGuideKinds.Spot:
                return Lead(guide.X, guide.Y, guide.Z, guide.Reason);
            case LandingGuideKinds.Pad:
                Pad = guide.HasPadCell ? LandingPadRef.Base(guide.PadCellX, guide.PadCellY, guide.PadCellZ) : LandingPadRef.Old(guide.PadIndex);
                return Lead(guide.X, guide.Y, guide.Z, guide.Reason, another: true);
            default:
                return End(guide.Reason);
        }
    }

    /// <summary>The answer about a pad, or the word that it is lost.</summary>
    public LandingNews OnReservation(PadReservation answer)
    {
        if (!Active || Pad is not { } pad || !IsAbout(answer, pad))
        {
            return default;
        }

        return answer.Ok ? Lead(answer.X, answer.Y, answer.Z, answer.Reason) : End(answer.Reason);
    }

    // A no may come without the name of the pad.
    private static bool IsAbout(PadReservation answer, LandingPadRef pad)
        => answer.HasPadCell ? pad == LandingPadRef.Base(answer.PadCellX, answer.PadCellY, answer.PadCellZ)
            : answer.PadIndex >= 0 ? pad == LandingPadRef.Old(answer.PadIndex)
            : !answer.Ok;

    private LandingNews Lead(float x, float y, float z, string? text, bool another = false)
    {
        bool same = !another && Phase != LandingPhase.Asking
            && Math.Abs(x - Rest.X) < SamePlace && Math.Abs(y - Rest.Y) < SamePlace && Math.Abs(z - Rest.Z) < SamePlace;
        if (same && Phase == LandingPhase.Flying)
        {
            return default; // only renewed
        }

        _tries = same ? _tries + 1 : 0;
        if (_tries >= MostTries)
        {
            Cancel();
            return new LandingNews(LandingNewsKind.Over, textKey: NoAnswerKey);
        }

        Rest = (x, y, z);
        _sinceRenewed = 0f;
        Enter(LandingPhase.Flying);
        return new LandingNews(LandingNewsKind.Way, text ?? string.Empty);
    }

    private LandingNews End(string? reason)
    {
        Cancel(); // a no to the second step may leave the pad reserved
        return string.IsNullOrEmpty(reason)
            ? new LandingNews(LandingNewsKind.Over, textKey: "ui.air.landing_off")
            : new LandingNews(LandingNewsKind.Over, reason!);
    }

    private bool Begin(LandingPadRef? pad)
    {
        if (Phase == LandingPhase.Asked)
        {
            return false;
        }

        Cancel();
        Pad = pad;
        _tries = 0;
        _sinceRenewed = 0f;
        Enter(LandingPhase.Asking);
        return true;
    }

    private void Enter(LandingPhase phase)
    {
        Phase = phase;
        Waited = 0f;
        _paused = false;
    }

    private void SendPad(byte kind)
    {
        var pad = Pad.GetValueOrDefault();
        if (pad.IsBase)
        {
            _network.SendBasePadApproach(kind, pad.CellX, pad.CellY, pad.CellZ);
        }
        else
        {
            _network.SendPadApproach(kind, pad.Index);
        }
    }
}
