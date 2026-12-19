// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.WorldHost;

/// <summary>
/// Server-rendered portal shells for the hosted-worlds control plane: landing (sign in / create account
/// with the required community-rules + beta acceptance), "My Worlds" management, and the rules page.
/// Pages are fully localized server-side into every language the game ships (German default, any other
/// via <c>?lang=</c> — see <see cref="PortalLocales"/>); the switcher lives in the shared header
/// (language picker) and, as plain links, in the footer. Self-contained like the per-instance
/// PortalPage (inline CSS + SVG logo, no shipped assets); the pages talk to /api with a Bearer session
/// from localStorage. Deliberately compact — the polished experience is the game itself.
/// <para>
/// The locale tables are trusted content (our own literals, like the inline strings they replaced), so
/// their few <c>&lt;b&gt;/&lt;code&gt;</c> tags are emitted as markup. Anything a player typed still goes
/// through HtmlEncode / the client-side <c>esc()</c>.
/// </para>
/// </summary>
public static class WorldHostPortalPages
{
    /// <summary>Serializer for the localized-string maps injected into the page scripts: the default
    /// encoder would escape every umlaut/ellipsis as \uXXXX. Relaxed escaping is safe here — the maps
    /// hold only our own static literals, never player input.</summary>
    private static readonly System.Text.Json.JsonSerializerOptions ScriptJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The API error codes the pages translate client-side. Kept as a list so the injected map
    /// and the locale files can be validated against each other.</summary>
    internal static readonly string[] ErrorCodes =
    [
        "accept_rules", "name_invalid", "password_short", "name_taken", "name_reserved", "name_blocked",
        "world_name_invalid", "world_limit", "no_capacity", "player_name_invalid", "terms_outdated",
        "world_not_found", "world_start_failed", "world_wake_failed", "stop_first", "upload_too_large",
        "upload_empty", "save_invalid", "save_missing", "rate_limited", "password_required",
        "wrong_password", "too_many_attempts", "world_password_invalid", "save_too_new", "world_needs_newer_server",
    ];

    /// <summary>The game website's entry point for a language (empty when the operator turned the link
    /// off). Only English has its own configured entry point; every other language falls back to the
    /// main URL — which is what the site itself does.</summary>
    /// <summary>Attribute-safe text. The pages quote attributes with single quotes, and locale strings
    /// carry apostrophes (French <c>qu'on t'appelle</c>) — pasted raw they end the attribute early and the
    /// rest of the sentence turns into stray attributes (#1354). Encodes the five characters that can break
    /// out of or alter an attribute value. Text nodes deliberately stay unencoded: translations carry
    /// inline markup (<c>&lt;b&gt;</c>) on purpose, so this is for attributes only.</summary>
    public static string Attr(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&#39;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);

    internal static string WebsiteUrl(WorldHostConfig? config, string lang)
    {
        if (config is null || string.IsNullOrWhiteSpace(config.WebsiteUrl))
        {
            return string.Empty;
        }

        return lang == "en" && !string.IsNullOrWhiteSpace(config.WebsiteUrlEn)
            ? config.WebsiteUrlEn.Trim()
            : config.WebsiteUrl.Trim();
    }

    /// <summary>Bare host of a website URL for use as link text ("www." dropped) — so a self-hoster's
    /// own URL shows their domain rather than a hardcoded one. Falls back to the raw value.</summary>
    private static string WebsiteLabel(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return url;
        }

        string host = uri.Host;
        return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
    }

    public static string Landing(WorldHostConfig config, string lang = PortalLocales.DefaultLang)
    {
        var t = PortalLocales.For(lang);

        // The footer carries the same link on every page, but a first-time visitor lands HERE and would
        // never scroll for it — the site is where the game itself, the downloads and the devblog live.
        string websiteLine = WebsiteUrl(config, t.Lang) is { Length: > 0 } siteUrl
            ? $@"<p class='sub'>{t.T("landing.websiteLine")}
 <a href='{System.Net.WebUtility.HtmlEncode(siteUrl)}' target='_blank' rel='noopener noreferrer'>{System.Net.WebUtility.HtmlEncode(WebsiteLabel(siteUrl))} ↗</a></p>"
            : string.Empty;

        // The rules link lives in a {rules} placeholder rather than inside the sentence: a translator
        // must never have to retype an href, and the query has to stay this page's language.
        string rulesLink = $"<a href='/rules{t.Query}'>{t.T("landing.signup.consentLink")}</a>";
        string termsLink = $"<a href='/rules{t.Query}'>{t.T("landing.terms.consentLink")}</a>";

        // Solo entry first (#1321): the same WebGL build the Play button deep-links into also runs a full
        // in-browser singleplayer — no account, no hosted world, no instance to wake. Until this block
        // existed, nothing on the portal linked to it, so every "play in your browser" visitor believed
        // they had to sign up and create a world. It is a plain GET form into /play/, so it works without
        // JavaScript; the script below only remembers the name and blocks an empty submit. The name is
        // sent along because the browser world keys its player on it (the client's "Explorer" fallback
        // would otherwise become that world's permanent identity).
        string body = $@"
<h1>Blocks Beyond the Stars — <span class='o'>{t.T("landing.worlds")}</span></h1>
<p class='sub'>{t.T("landing.sub")}</p>
{websiteLine}
<form class='card solo' id='solo-form' method='get' action='/play/' novalidate>
 <h2>{t.T("landing.solo.title")}</h2>
 <p class='hint'>{t.T("landing.solo.hint")}</p>
 <input type='hidden' name='singleplayer' value='1'>
 <input type='hidden' name='lang' value='{t.Lang}'>
 <label for='solo-name'>{t.T("landing.solo.name")}</label>
 <input id='solo-name' name='player_name' autocomplete='nickname' spellcheck='false' placeholder='{Attr(t.T("landing.solo.namePlaceholder"))}' maxlength='24'>
 <div id='solo-msg' role='status' aria-live='polite' aria-atomic='true'></div>
 <button type='submit' class='playnow'>{t.T("landing.solo.play")}</button>
</form>
<div class='card how'>
 <h2>{t.T("landing.how.title")}</h2>
 <ol>
  <li>{t.T("landing.how.step1")}</li>
  <li>{t.T("landing.how.step2")}</li>
  <li>{t.T("landing.how.step3")}</li>
 </ol>
 <p class='hint'>{t.T("landing.how.hint")}</p>
</div>
<div class='kids'>🧒 {t.T("landing.kids")}</div>
<div class='beta'>⚠ <b>{t.T("landing.beta.label")}</b> {t.T("landing.beta.text")}</div>
<div id='msg' role='status' aria-live='polite' aria-atomic='true'></div>
<div class='cols'>
 <form class='card' id='su-form' novalidate>
  <h2>{t.T("landing.createAccount")}</h2>
  <label for='su-name'>{t.T("landing.accountName")}</label>
  <input id='su-name' name='account' autocomplete='username' autocapitalize='none' spellcheck='false' placeholder='{Attr(t.T("landing.accountNamePlaceholder"))}' maxlength='24'>
  <label for='su-pass'>{t.T("landing.password")}</label>
  <input id='su-pass' name='new-password' type='password' autocomplete='new-password' placeholder='{Attr(t.T("landing.passwordPlaceholder"))}'>
  <p class='hint'>{t.T("landing.signup.hint")}</p>
  <label class='consent'><input type='checkbox' id='su-accept'> <span>{t.T("landing.signup.consent", ("rules", rulesLink))}</span></label>
  <button type='submit'>{t.T("landing.createAccount")}</button>
  <div id='su-codes' hidden>
    <h2 id='su-codes-title' tabindex='-1'>{t.T("landing.codes.title")}</h2>
    <p class='hint'>{t.T("landing.codes.hint")}</p>
    <p id='su-codes-list' style='font-size:1.5em'></p>
    <button type='button' onclick=""location.href='/worlds'+LQ"">{t.T("landing.codes.continue")}</button>
  </div>
 </form>
 <div class='card'>
  <h2>{t.T("landing.signIn")}</h2>
  <form id='li-form' novalidate>
   <label for='li-name'>{t.T("landing.accountName")}</label>
   <input id='li-name' name='account' autocomplete='username' autocapitalize='none' spellcheck='false' maxlength='24'>
   <label for='li-pass'>{t.T("landing.password")}</label>
   <input id='li-pass' name='password' type='password' autocomplete='current-password'>
   <button type='submit'>{t.T("landing.signIn")}</button>
  </form>
  <p class='hint'><button type='button' class='linky' id='li-recover-toggle' aria-expanded='false' aria-controls='li-recover'>{t.T("landing.recover.toggle")}</button></p>
  <form id='li-recover' novalidate hidden>
    <label for='rc-name'>{t.T("landing.accountName")}</label>
    <input id='rc-name' name='account' autocomplete='username' autocapitalize='none' spellcheck='false' maxlength='24'>
    <label for='rc-code'>{t.T("landing.recover.code")}</label>
    <input id='rc-code' name='code' autocomplete='off' autocapitalize='characters' spellcheck='false' placeholder='{Attr(t.T("landing.recover.codePlaceholder"))}' maxlength='12'>
    <label for='rc-pass'>{t.T("landing.recover.newPassword")}</label>
    <input id='rc-pass' name='new-password' type='password' autocomplete='new-password' placeholder='{Attr(t.T("landing.passwordPlaceholder"))}'>
    <button type='submit'>{t.T("landing.recover.submit")}</button>
  </form>
  <form id='li-terms' novalidate hidden>
    <p>{t.T("landing.terms.changed")}</p>
    <label class='consent'><input type='checkbox' id='li-accept'> <span>{t.T("landing.terms.consent", ("rules", termsLink))}</span></label>
    <button type='submit'>{t.T("landing.terms.submit")}</button>
  </form>
 </div>
</div>" + LandingScript
            .Replace("__TERMS__", config.TermsVersion.ToString())
            .Replace("__L__", System.Text.Json.JsonSerializer.Serialize(new
            {
                acceptFirst = t.T("landing.js.acceptFirst"),
                wrongLogin = t.T("landing.js.wrongLogin"),
                needName = t.T("landing.js.needName"),
                err = t.T("common.error"),
            }, ScriptJson))
            .Replace("__LQ__", t.Query);

        return Shell($"Blocks Beyond the Stars — {t.T("landing.worlds")}", body, t.Lang, config);
    }

    // Plain (non-interpolated) verbatim script: single braces stay single, localized strings arrive
    // via the injected __L__ JSON so the JS itself needs no per-language variants.
    private const string LandingScript = @"
<script>
const TERMS = __TERMS__;
const L = __L__;
const LQ = '__LQ__'; // keeps ?lang= across the JS navigations (the bbs_lang cookie is the fallback)
function say(t){document.getElementById('msg').textContent = t||'';}
// Blocking validation: say() alone only updates the status line — a keyboard/screen-reader user is left
// without a target. Moving focus to the field that needs fixing names the problem where it happened (#574).
function fail(t, id){ say(t); const e = document.getElementById(id); if(e) e.focus(); }
async function post(url, body){
  const r = await fetch(url, {method:'POST', headers:{'Content-Type':'application/json'}, body: JSON.stringify(body)});
  let j = null; try { j = await r.json(); } catch {}
  return {ok: r.ok, status: r.status, j};
}
async function signup(){
  if(!document.getElementById('su-accept').checked) return fail(L.acceptFirst, 'su-accept');
  const r = await post('/api/signup', {name: v('su-name'), password: v('su-pass'), acceptedTermsVersion: TERMS});
  if(!r.ok) return say(bbsErr(r.j, L.err));
  localStorage.setItem('bbs_session', r.j.sessionToken);
  // Rescue codes exist exactly once, in this answer — the page must show them before moving on.
  if(r.j.recoveryCodes && r.j.recoveryCodes.length){
    document.getElementById('su-codes-list').textContent = r.j.recoveryCodes.join('   ');
    document.getElementById('su-codes').hidden = false;
    // Codes are shown once, ever — move focus into the panel so it cannot be missed by anyone who
    // does not see the page change.
    document.getElementById('su-codes-title').focus();
    return;
  }
  location.href='/worlds'+LQ;
}
async function recover(){
  const r = await post('/api/recover', {name: v('rc-name'), code: v('rc-code'), newPassword: v('rc-pass')});
  if(!r.ok) return say(bbsErr(r.j, L.err));
  localStorage.setItem('bbs_session', r.j.sessionToken); location.href='/worlds'+LQ;
}
let pendingSession = null;
async function login(){
  const r = await post('/api/login', {name: v('li-name'), password: v('li-pass'), acceptedTermsVersion: 0});
  if(!r.ok) return say(r.status===401 ? L.wrongLogin : bbsErr(r.j, L.err));
  if(r.j.termsOutdated){ pendingSession = r.j.sessionToken; document.getElementById('li-terms').hidden = false; return; }
  localStorage.setItem('bbs_session', r.j.sessionToken); location.href='/worlds'+LQ;
}
async function reaccept(){
  if(!document.getElementById('li-accept').checked) return fail(L.acceptFirst, 'li-accept');
  await fetch('/api/accept-terms', {method:'POST', headers:{'Authorization':'Bearer '+pendingSession}});
  localStorage.setItem('bbs_session', pendingSession); location.href='/worlds'+LQ;
}
function v(id){return document.getElementById(id).value.trim();}
// Real <form>s, so pressing Enter in any field runs the flow that field belongs to (#574). Recovery and
// re-accept are SIBLING forms of the sign-in form, never nested ones: HTML forbids nested forms, and
// inside the sign-in form their Enter/submit would have triggered the login instead.
function wire(id, fn){
  document.getElementById(id).addEventListener('submit', function(e){ e.preventDefault(); fn(); });
}
wire('su-form', signup); wire('li-form', login); wire('li-recover', recover); wire('li-terms', reaccept);
// Solo entry (#1321): the form itself is a plain GET into /play/ (works without script). The script
// remembers the name under the same key My Worlds uses, so both paths share one identity, and refuses an
// empty submit with focus on the field — the browser world would otherwise be keyed on a placeholder.
(function(){
  const f = document.getElementById('solo-form'), n = document.getElementById('solo-name'), m = document.getElementById('solo-msg');
  if(!f || !n) return;
  n.value = localStorage.getItem('bbs_player_name') || '';
  n.addEventListener('input', function(){ localStorage.setItem('bbs_player_name', n.value.trim()); });
  f.addEventListener('submit', function(e){
    const name = n.value.trim();
    if(!name){ e.preventDefault(); m.textContent = L.needName; n.focus(); return; }
    n.value = name; // the GET submit carries exactly this as ?player_name=
    localStorage.setItem('bbs_player_name', name);
  });
})();
// 'Forgot your password?' is a disclosure: the trigger carries the open/closed state, and focus moves
// into the panel it reveals instead of staying behind on the trigger.
document.getElementById('li-recover-toggle').addEventListener('click', function(){
  const box = document.getElementById('li-recover'), opening = box.hidden;
  box.hidden = !opening;
  this.setAttribute('aria-expanded', opening ? 'true' : 'false');
  if(opening) document.getElementById('rc-name').focus();
});
</script>";

    public static string Worlds(WorldHostConfig config, string lang = PortalLocales.DefaultLang)
    {
        var t = PortalLocales.For(lang);

        string body = $@"
<h1>{t.T("worlds.title", ("worlds", $"<span class='o'>{t.T("landing.worlds")}</span>"))}</h1>
<div class='beta'>⚠ Beta: {t.T("worlds.beta")}</div>
<div id='msg' role='status' aria-live='polite' aria-atomic='true'></div>
<div id='notices'></div>
<div class='card'>
 <h2>{t.T("worlds.playerName.title")}</h2>
 <label for='player-name'>{t.T("worlds.playerName.label")}</label>
 <input id='player-name' name='player-name' autocomplete='nickname' maxlength='24'>
 <p class='hint'>{t.T("worlds.playerName.hint")}</p>
 <p class='hint'><a id='solo-link' href='/play/?singleplayer=1&amp;lang={t.Lang}'>{t.T("worlds.solo.link")}</a></p>
</div>
<form class='card' id='w-form' novalidate>
 <h2>{t.T("worlds.new.title")}</h2>
 <label for='w-name'>{t.T("worlds.new.name")}</label>
 <input id='w-name' name='world-name' maxlength='40'>
 <details>
  <summary>{t.T("worlds.new.protect")}</summary>
  <label for='w-pass'>{t.T("landing.password")}</label>
  <input id='w-pass' type='password' placeholder='{Attr(t.T("worlds.new.passwordPlaceholder"))}' maxlength='24' autocomplete='new-password'>
  <label for='w-pass2'>{t.T("worlds.new.repeat")}</label>
  <input id='w-pass2' type='password' maxlength='24' autocomplete='new-password'>
  <p class='hint'>{t.T("worlds.new.hint")}</p>
 </details>
 <button id='w-create' type='submit'>{t.T("worlds.new.submit")}</button>
</form>
<div id='list'></div>
<div class='card'>
 <h2>{t.T("worlds.public.title")}</h2>
 <p class='hint'>{t.T("worlds.public.hint")}</p>
 <div id='public-list'></div>
</div>
<div class='card'>
 <h2>{t.T("worlds.feedback.title")}</h2>
 <p class='hint'>{t.T("worlds.feedback.hint")}</p>
 <form id='f-form' novalidate>
  <label for='f-msg'>{t.T("worlds.feedback.label")}</label>
  <input id='f-msg' name='idea' maxlength='500'>
  <button type='submit'>{t.T("worlds.feedback.submit")}</button>
 </form>
 <details>
  <summary>{t.T("worlds.report.summary")}</summary>
  <p class='hint'>{t.T("worlds.report.hint")}</p>
  <form id='r-form' novalidate>
   <label for='r-name'>{t.T("worlds.playerName.label")}</label>
   <input id='r-name' name='reported-name' autocapitalize='none' maxlength='24'>
   <label for='r-cat'>{t.T("worlds.report.category")}</label>
   <select id='r-cat' name='category'><option value='chat'>{t.T("worlds.report.cat.chat")}</option><option value='name'>{t.T("worlds.report.cat.name")}</option><option value='griefing'>{t.T("worlds.report.cat.griefing")}</option><option value='other'>{t.T("worlds.report.cat.other")}</option></select>
   <label for='r-world'>{t.T("worlds.report.world")}</label>
   <select id='r-world' name='world'><option value=''>{t.T("worlds.report.worldNone")}</option></select>
   <label for='r-msg'>{t.T("worlds.report.what")}</label>
   <input id='r-msg' name='what-happened' maxlength='500'>
   <button type='submit'>{t.T("worlds.report.submit")}</button>
  </form>
  <p class='hint'>{t.T("worlds.report.footer")}</p>
 </details>
</div>
<div class='card'>
 <details>
  <summary>{t.T("worlds.delete.summary")}</summary>
  <p class='hint'>{t.T("worlds.delete.hint")}</p>
  <button class='danger' onclick='deleteAccount()'>{t.T("worlds.delete.button")}</button>
 </details>
</div>
<p><a href='/rules{t.Query}'>{t.T("shell.rules")}</a> · <button type='button' class='linky' onclick=""localStorage.removeItem('bbs_session');location.href='/'"">{t.T("worlds.signOut")}</button></p>" + WorldsScript
            .Replace("__L__", System.Text.Json.JsonSerializer.Serialize(new
            {
                err = t.T("common.error"),
                needName = t.T("worlds.js.needName"),
                waking = t.T("worlds.js.waking"),
                ready = t.T("worlds.js.ready"),
                playNow = t.T("worlds.js.playNow"),
                joinInGame = t.T("worlds.js.joinInGame"),
                token = t.T("worlds.js.token"),
                play = t.T("worlds.js.play"),
                stop = t.T("worlds.js.stop"),
                dlSave = t.T("worlds.js.dlSave"),
                upSave = t.T("worlds.js.upSave"),
                del = t.T("worlds.js.del"),
                delConfirm = t.T("worlds.js.delConfirm"),
                noWorlds = t.T("worlds.js.noWorlds"),
                soloLink = t.T("worlds.solo.link"),
                creating = t.T("worlds.js.creating"),
                created = t.T("worlds.js.created"),
                stopping = t.T("worlds.js.stopping"),
                stopDone = t.T("worlds.js.stopDone"),
                deleting = t.T("worlds.js.deleting"),
                delDone = t.T("worlds.js.delDone"),
                makePublic = t.T("worlds.js.makePublic"),
                makePrivate = t.T("worlds.js.makePrivate"),
                publicOn = t.T("worlds.js.publicOn"),
                publicOff = t.T("worlds.js.publicOff"),
                publicBadge = t.T("worlds.js.publicBadge"),
                publicConfirm = t.T("worlds.js.publicConfirm"),
                publicNeedsPw = t.T("worlds.js.publicNeedsPw"),
                noPublic = t.T("worlds.js.noPublic"),
                uploading = t.T("worlds.js.uploading"),
                upDone = t.T("worlds.js.upDone"),
                reported = t.T("worlds.js.reported"),
                feedbackThanks = t.T("worlds.js.feedbackThanks"),
                feedbackEmpty = t.T("worlds.js.feedbackEmpty"),
                delAcc1 = t.T("worlds.js.delAcc1"),
                delAcc2 = t.T("worlds.js.delAcc2"),
                pw = t.T("worlds.js.pw"),
                pwOff = t.T("worlds.js.pwOff"),
                pwProtected = t.T("worlds.js.pwProtected"),
                pwNew = t.T("worlds.js.pwNew"),
                pwRepeat = t.T("worlds.js.pwRepeat"),
                pwSet = t.T("worlds.js.pwSet"),
                pwRemove = t.T("worlds.js.pwRemove"),
                pwMismatch = t.T("worlds.js.pwMismatch"),
                pwEnter = t.T("worlds.js.pwEnter"),
                pwSetDone = t.T("worlds.js.pwSetDone"),
                pwRemovedDone = t.T("worlds.js.pwRemovedDone"),
                pwRemoveConfirm = t.T("worlds.js.pwRemoveConfirm"),
                pwNeedPrompt = t.T("worlds.js.pwNeedPrompt"),
                pwWrongPrompt = t.T("worlds.js.pwWrongPrompt"),
                banTitle = t.T("worlds.js.banTitle"),
                banPerm = t.T("worlds.js.banPerm"),
                banUntil = t.T("worlds.js.banUntil"),
                banSince = t.T("worlds.js.banSince"),
                noticeTitle = t.T("worlds.js.noticeTitle"),
                noticeReason = t.T("worlds.js.noticeReason"),
                noticeAppeal = t.T("worlds.js.noticeAppeal"),
                noticeUnbanned = t.T("worlds.js.noticeUnbanned"),
                noticeWorldDeleted = t.T("worlds.js.noticeWorldDeleted"),
                noticeOk = t.T("worlds.js.noticeOk"),
                reasons = new
                {
                    chat = t.T("worlds.js.reason.chat"),
                    griefing = t.T("worlds.js.reason.griefing"),
                    cheating = t.T("worlds.js.reason.cheating"),
                    name = t.T("worlds.js.reason.name"),
                    other = t.T("worlds.js.reason.other"),
                },
                mod = t.T("worlds.js.mod"),
                modHint = t.T("worlds.js.modHint"),
                modNone = t.T("worlds.js.modNone"),
                modVisitors = t.T("worlds.js.modVisitors"),
                modNoVisitors = t.T("worlds.js.modNoVisitors"),
                modBlock = t.T("worlds.js.modBlock"),
                modUnblock = t.T("worlds.js.modUnblock"),
                modKick = t.T("worlds.js.modKick"),
                modReason = t.T("worlds.js.modReason"),
                modBlocked = t.T("worlds.js.modBlocked"),
                modUnblocked = t.T("worlds.js.modUnblocked"),
                modKicked = t.T("worlds.js.modKicked"),
                modNotOnline = t.T("worlds.js.modNotOnline"),
                st = new
                {
                    stopped = t.T("worlds.js.status.stopped"),
                    starting = t.T("worlds.js.status.starting"),
                    running = t.T("worlds.js.status.running"),
                    archived = t.T("worlds.js.status.archived"),
                    needsUpdate = t.T("worlds.js.status.needs_update"),
                },
            }, ScriptJson));

        return Shell(
            $"{t.T("worlds.title", ("worlds", t.T("landing.worlds")))} — Blocks Beyond the Stars",
            body, t.Lang, config);
    }

    private const string WorldsScript = @"
<script>
const S = localStorage.getItem('bbs_session');
if(!S) location.href='/';
const H = {'Authorization':'Bearer '+S, 'Content-Type':'application/json'};
const L = __L__;
function say(t){
  const m = document.getElementById('msg'); m.textContent = t||'';
  // The message line lives at the top — surface it when an action further down reports something.
  if(t) m.scrollIntoView({behavior:'smooth', block:'nearest'});
}
// Like say(), but with an animated spinner in front — for actions that run in the background (waking,
// creating, stopping, deleting, uploading) so a slow action never looks like nothing happened. A later
// say() (success or error) sets textContent, which clears the spinner.
function busy(t){
  const m = document.getElementById('msg');
  m.innerHTML = '<span class=""spin""></span>' + esc(t||'');
  m.scrollIntoView({behavior:'smooth', block:'nearest'});
}
// Blocking validation: announce on the status line AND move focus to the field that needs fixing, so a
// keyboard/screen-reader user is told where the problem is rather than only that there is one (#574).
function fail(t, id){ say(t); const e = document.getElementById(id); if(e) e.focus(); }
async function api(method, url, body){
  const r = await fetch(url, {method, headers:H, body: body?JSON.stringify(body):undefined});
  if(r.status===401){ location.href='/'; return null; }
  let j=null; try{ j=await r.json(); }catch{}
  if(!r.ok){ say(bbsErr(j, L.err)); return null; }
  return j||{};
}
// The status chip of a world card. A world whose save the server refused as written by a newer version of the
// game (#2464) says so instead of a plain 'stopped' — Play would only answer the same.
function stChip(w){
  return w.needsNewerServer
    ? `<span class='st stopped'>${L.st.needsUpdate}</span>`
    : `<span class='st ${w.status}'>${L.st[w.status]||w.status}</span>`;
}
async function load(){
  const j = await api('GET','/api/worlds'); if(!j) return;
  const el = document.getElementById('list'); el.innerHTML='';
  for(const w of j.worlds){
    const d = document.createElement('div'); d.className='card world';
    d.innerHTML = `<h2>${esc(w.name)} ${w.hasPassword?`<span title='${L.pwProtected}'>🔒</span> `:''}${w.isPublic?`<span title='${L.publicBadge}'>🌍</span> `:''}${stChip(w)}</h2>
      <button onclick=""joinWorld('${w.id}')"">${L.play}</button>
      <button onclick=""stopWorld('${w.id}', this)"">${L.stop}</button>
      <button onclick=""dlSave('${w.id}')"">${L.dlSave}</button>
      <label class='up'>${L.upSave}<input type='file' style='display:none' onchange=""upSave('${w.id}', this.files[0])""></label>
      <button class='danger' onclick=""delWorld('${w.id}', '${esc(w.name)}', this)"">${L.del}</button>
      <details><summary>${L.pw} ${w.hasPassword?'🔒':L.pwOff}</summary>
        <form onsubmit=""event.preventDefault();setWorldPassword('${w.id}')"" novalidate>
          <label for='p1-${w.id}'>${L.pwNew}</label>
          <input id='p1-${w.id}' type='password' maxlength='24' autocomplete='new-password'>
          <label for='p2-${w.id}'>${L.pwRepeat}</label>
          <input id='p2-${w.id}' type='password' maxlength='24' autocomplete='new-password'>
          <button type='submit'>${L.pwSet}</button>
          ${w.hasPassword?`<button type='button' onclick=""removeWorldPassword('${w.id}')"">${L.pwRemove}</button>`:''}
        </form>
      </details>
      ${w.hasPassword
        ? `<button onclick=""setVisibility('${w.id}', ${!w.isPublic})"">${w.isPublic?L.makePrivate:L.makePublic}</button>`
        : `<p class='hint'>${L.publicNeedsPw}</p>`}
      <details ontoggle=""if(this.open) loadBans('${w.id}')""><summary>${L.mod}</summary>
        <div id='bans-${w.id}'></div>
      </details>
      <div class='grant' id='g-${w.id}'></div>`;
    el.appendChild(d);
  }
  // A player who signed up only to play alone must not have to create a hosted world (#1321).
  if(!j.worlds.length) el.innerHTML = `<p class='hint'>${L.noWorlds} <a href='${esc(soloUrl())}'>${L.soloLink}</a></p>`;
  const rw = document.getElementById('r-world'); const keep = rw.value;
  rw.length = 1; // keep the '(optional)' placeholder, rebuild the rest from the fresh list
  for(const w of j.worlds){ const o=document.createElement('option'); o.value=w.id; o.textContent=w.name; rw.appendChild(o); }
  rw.value = keep && [...rw.options].some(o=>o.value===keep) ? keep : '';
}
async function loadPublic(){
  // The public browser: worlds other players opted to list. Join reuses joinWorld(), which prompts for
  // the (required) password — public worlds are always password-gated.
  const j = await api('GET','/api/worlds/public'); if(!j) return;
  const el = document.getElementById('public-list'); el.innerHTML='';
  for(const w of j.worlds){
    const d = document.createElement('div'); d.className='card world';
    d.innerHTML = `<h2>${esc(w.name)} <span title='${L.pwProtected}'>🔒</span> ${stChip(w)}</h2>
      <button onclick=""joinWorld('${w.id}', null, 'gp-${w.id}')"">${L.play}</button>
      <div class='grant' id='gp-${w.id}'></div>`;
    el.appendChild(d);
  }
  if(!j.worlds.length) el.innerHTML = `<p class='hint'>${L.noPublic}</p>`;
}
async function setVisibility(id, makePublic){
  if(makePublic && !confirm(L.publicConfirm)) return;
  const j = await api('POST',`/api/worlds/${id}/visibility`,{public: makePublic});
  if(j){ say(makePublic ? L.publicOn : L.publicOff); await load(); loadPublic(); }
}
async function createWorld(){
  const pw = document.getElementById('w-pass').value, pw2 = document.getElementById('w-pass2').value;
  if(pw !== pw2){ fail(L.pwMismatch, 'w-pass2'); return; }
  // Disable the button + show progress so the create → re-fetch round-trip never looks like a frozen
  // no-op (the new world used to appear only after a manual refresh, #creating-feedback).
  const btn = document.getElementById('w-create'); btn.disabled = true; busy(L.creating);
  const j = await api('POST','/api/worlds',{name: document.getElementById('w-name').value.trim(), password: pw||null});
  if(j){ for(const f of ['w-name','w-pass','w-pass2']) document.getElementById(f).value=''; await load(); say(L.created); }
  btn.disabled = false;
}
async function setWorldPassword(id){
  const pw = document.getElementById('p1-'+id).value, pw2 = document.getElementById('p2-'+id).value;
  if(!pw){ fail(L.pwEnter, 'p1-'+id); return; }
  if(pw !== pw2){ fail(L.pwMismatch, 'p2-'+id); return; }
  if(await api('POST',`/api/worlds/${id}/password`,{password: pw})){ say(L.pwSetDone); load(); }
}
async function removeWorldPassword(id){
  if(!confirm(L.pwRemoveConfirm)) return;
  // Removing the password also un-lists a public world server-side — refresh both views.
  if(await api('POST',`/api/worlds/${id}/password`,{password: ''})){ say(L.pwRemovedDone); await load(); loadPublic(); }
}
async function joinWorld(id, pw, grantId){
  grantId = grantId || ('g-'+id);
  // Read the shared player-name field instead of a jarring prompt() — the field is prefilled and
  // persisted, so tapping Play goes straight to waking the world rather than asking a question first.
  const pn = document.getElementById('player-name');
  const name = (pn.value||'').trim();
  if(!name){ say(L.needName); pn.focus(); pn.scrollIntoView({behavior:'smooth', block:'center'}); return; }
  localStorage.setItem('bbs_player_name', name);
  for(;;){
    busy(L.waking);
    const r = await fetch(`/api/worlds/${id}/join`, {method:'POST', headers:H, body: JSON.stringify({playerName:name, password: pw||null})});
    if(r.status===401){ location.href='/'; return; }
    let j=null; try{ j=await r.json(); }catch{}
    if(r.ok){
      // Refresh the list FIRST (the world just woke, its status chip changed) — load() rebuilds every
      // card with an empty grant div, so rendering the grant before awaiting it made Play look like a
      // no-op (#252).
      await load();
      say(L.ready);
      // The portal's language rides along, so the browser client's loading shell greets the player in
      // the same language they just used to get here (#970).
      const playUrl = `/play/?auto_join=1&player_name=${encodeURIComponent(name)}`
        + `&server_host=${encodeURIComponent(j.wssUrl)}&hosted_token=${encodeURIComponent(j.joinToken)}`
        + `&world_id=${encodeURIComponent(j.worldId)}&lang=${encodeURIComponent(PAGE_LANG)}`;
      // Primary action = the browser-play button (can't auto-open a popup after the await — the click
      // gesture is spent — so it's a link the player taps with a fresh gesture). Native host/port/token
      // tucked into a details so desktop players can still copy it without cluttering the main action.
      const g = document.getElementById(grantId);
      g.innerHTML =
        `<p><a class='playnow' href='${esc(playUrl)}' target='_blank' rel='noopener'>${L.playNow}</a></p>
         <details><summary>${L.joinInGame}</summary>
         <p class='hint'>Host <code>${esc(j.nativeHost)}</code> Port <code>${j.nativePort}</code><br>
         ${L.token}: <code>${esc(j.joinToken)}</code></p></details>`;
      g.scrollIntoView({behavior:'smooth', block:'center'});
      return;
    }
    if(j && (j.code==='password_required' || j.code==='wrong_password')){
      say(j.code==='wrong_password' ? bbsErr(j,'') : '');
      pw = prompt(j.code==='wrong_password' ? L.pwWrongPrompt : L.pwNeedPrompt);
      if(!pw){ say(''); return; }
      continue;
    }
    say(bbsErr(j, L.err));
    return;
  }
}
async function stopWorld(id, btn){
  // Show progress + disable the button: stopping runs a docker stop in the background, so without this
  // the click looked like a no-op until the list refreshed (world-lifecycle UX).
  if(btn) btn.disabled = true; busy(L.stopping);
  if(await api('POST',`/api/worlds/${id}/stop`)){ await load(); say(L.stopDone); }
  else if(btn) btn.disabled = false;
}
async function delWorld(id, name, btn){
  if(!confirm(L.delConfirm.replace('%s', name))) return;
  if(btn) btn.disabled = true; busy(L.deleting);
  if(await api('DELETE',`/api/worlds/${id}`)!==null){ await load(); say(L.delDone); }
  else if(btn) btn.disabled = false;
}
async function dlSave(id){
  const r = await fetch(`/api/worlds/${id}/save`, {headers:{'Authorization':'Bearer '+S}});
  if(!r.ok){ let j=null; try{ j=await r.json(); }catch{}; return say(bbsErr(j, L.err)); }
  const b = await r.blob(); const a = document.createElement('a');
  a.href = URL.createObjectURL(b); a.download = `${id}-world.db`; a.click(); URL.revokeObjectURL(a.href);
}
async function upSave(id, file){
  if(!file) return;
  busy(L.uploading);
  const r = await fetch(`/api/worlds/${id}/save`, {method:'POST', headers:{'Authorization':'Bearer '+S}, body: file});
  let j=null; try{ j=await r.json(); }catch{}
  say(r.ok ? L.upDone : bbsErr(j, L.err));
}
async function report(){
  const j = await api('POST','/api/reports',{reportedName:v('r-name'), category:document.getElementById('r-cat').value, message:v('r-msg'), worldId:document.getElementById('r-world').value});
  if(j){ say(L.reported); document.getElementById('r-name').value=''; document.getElementById('r-msg').value=''; }
}
async function sendFeedback(){
  const msg = v('f-msg');
  if(!msg){ fail(L.feedbackEmpty, 'f-msg'); return; }
  // Game feedback rides the reports pipe with its own category and no reported player.
  const j = await api('POST','/api/reports',{reportedName:'', category:'feedback', message:msg, worldId:''});
  if(j){ say(L.feedbackThanks); document.getElementById('f-msg').value=''; }
}
async function deleteAccount(){
  if(!confirm(L.delAcc1)) return;
  if(!confirm(L.delAcc2)) return;
  if(await api('DELETE','/api/account')!==null){ localStorage.removeItem('bbs_session'); location.href='/'; }
}
// ---- Moderation messages (#496): why the account is blocked, and what happened to a deleted world.
// Polled on load because a ban can land long after the session was created — the login answer alone
// would never reach a player who stays signed in for weeks.
function day(unix){ return unix>0 ? new Date(unix*1000).toLocaleDateString() : ''; }
function reasonText(code, reason){
  const t = code ? (L.reasons[code] || code) : '';
  if(!reason) return t;
  return t ? t + ' — ' + reason : reason;
}
async function loadNotices(){
  const r = await fetch('/api/notices', {headers:H});
  if(!r.ok) return;                       // never let a message poll break the worlds page
  let j=null; try{ j=await r.json(); }catch{}
  if(!j) return;
  const el = document.getElementById('notices');
  const parts = [];
  if(j.banned){
    parts.push(`<h2>${L.banTitle}</h2>`);
    if(j.bannedAt>0) parts.push(`<p>${esc(L.banSince.replace('%s', day(j.bannedAt)))}</p>`);
    parts.push(`<p>${esc(j.bannedUntil>0 ? L.banUntil.replace('%s', day(j.bannedUntil)) : L.banPerm)}</p>`);
    const why = reasonText(j.banReasonCode, j.banReason);
    if(why) parts.push(`<p><b>${L.noticeReason}</b> ${esc(why)}</p>`);
    parts.push(`<p class='hint'>${esc(L.noticeAppeal)}</p>`);
  }
  for(const n of (j.notices||[])){
    if(n.kind==='banned' && j.banned) continue;   // already spelled out above
    if(n.kind==='world_deleted'){
      parts.push(`<p>${esc(L.noticeWorldDeleted.replace('%s', n.subject))}</p>`);
      if(n.reason) parts.push(`<p><b>${L.noticeReason}</b> ${esc(n.reason)}</p>`);
    } else if(n.kind==='unbanned'){
      parts.push(`<p>${esc(L.noticeUnbanned)}</p>`);
    } else {
      const t = reasonText(n.reasonCode, n.reason);
      if(t) parts.push(`<p>${esc(t)}</p>`);
    }
  }
  if(!parts.length){ el.innerHTML=''; return; }
  if(!j.banned) parts.unshift(`<h2>${L.noticeTitle}</h2>`);
  el.innerHTML = `<div class='card'>${parts.join('')}<button onclick='ackNotices()'>${L.noticeOk}</button></div>`;
}
async function ackNotices(){
  await fetch('/api/notices/ack', {method:'POST', headers:H, body: JSON.stringify({id:0})});
  loadNotices();   // the ban banner stays if the account is still blocked — only the messages clear
}
// ---- Per-world ban list (#497): the owner's own lever, next to the world's password and visibility.
async function loadBans(id){
  const el = document.getElementById('bans-'+id); if(!el) return;
  const j = await api('GET',`/api/worlds/${id}/bans`); if(!j) return;
  const blocked = new Set((j.bans||[]).map(b=>(b.playerName||'').toLowerCase()));
  const rows = (j.bans||[]).map(b =>
    `<p>${esc(b.playerName)}${b.reason?' — '+esc(b.reason):''}
     <button onclick=""unbanPlayer('${id}', ${b.id})"">${L.modUnblock}</button></p>`);
  const visitors = (j.visitors||[]).filter(v=>!blocked.has((v.playerName||'').toLowerCase())).map(v =>
    `<p>${esc(v.playerName)}
     <button onclick=""kickPlayer('${id}', '${esc(v.playerName)}')"">${L.modKick}</button>
     <button class='danger' onclick=""banPlayer('${id}', '${esc(v.playerName)}', '${esc(v.accountId)}')"">${L.modBlock}</button></p>`);
  el.innerHTML = `<p class='hint'>${L.modHint}</p>`
    + (rows.length ? rows.join('') : `<p class='hint'>${L.modNone}</p>`)
    + `<h3>${L.modVisitors}</h3>`
    + (visitors.length ? visitors.join('') : `<p class='hint'>${L.modNoVisitors}</p>`)
    + `<label for='bans-reason-${id}'>${L.modReason}</label>`
    + `<input id='bans-reason-${id}' maxlength='200'>`;
}
async function banPlayer(id, playerName, accountId){
  const reason = (document.getElementById('bans-reason-'+id)||{}).value || '';
  // The block always holds; the kick behind it only reaches someone who is in the world right now (#502).
  const j = await api('POST',`/api/worlds/${id}/bans`,{playerName, accountId, reason, kick:true});
  if(j){ say(j.kicked ? L.modBlocked : L.modBlocked + ' ' + L.modNotOnline); loadBans(id); }
}
async function unbanPlayer(id, banId){
  if(await api('DELETE',`/api/worlds/${id}/bans/${banId}`)!==null){ say(L.modUnblocked); loadBans(id); }
}
async function kickPlayer(id, playerName){
  // A 200 only means the request was understood — `kicked` says whether anyone was actually thrown out.
  const j = await api('POST',`/api/worlds/${id}/kick`,{playerName});
  if(j){ say(j.kicked ? L.modKicked : L.modNotOnline); }
}
function v(id){return document.getElementById(id).value.trim();}
function esc(s){return String(s).replace(/[&<>""']/g, c=>({'&':'&amp;','<':'&lt;','>':'&gt;','""':'&quot;',""'"":'&#39;'}[c]));}
// Shared player-name field: prefilled from the last used name and persisted as it changes, so joining
// any world (own or public) never has to prompt for it.
(function(){ const pn=document.getElementById('player-name'); if(pn){ pn.value=localStorage.getItem('bbs_player_name')||''; pn.addEventListener('input',()=>localStorage.setItem('bbs_player_name', pn.value.trim())); } })();
// Solo link (#1321): the in-browser singleplayer needs no world at all — the link carries the player name
// from the field above (the browser world keys its player on it) and this page's language.
function soloUrl(){
  const n=(document.getElementById('player-name').value||'').trim();
  return '/play/?singleplayer=1'+(n?'&player_name='+encodeURIComponent(n):'')+'&lang='+encodeURIComponent(PAGE_LANG);
}
(function(){ const sl=document.getElementById('solo-link'), pn=document.getElementById('player-name'); if(!sl||!pn) return; const upd=()=>{ sl.href=soloUrl(); }; upd(); pn.addEventListener('input', upd); })();
// Real <form>s so Enter in a field runs that card's action instead of doing nothing (#574). Each card
// owns its own form — the report form sits inside the feedback card's <details>, never nested in it.
function wire(id, fn){
  const f = document.getElementById(id);
  if(f) f.addEventListener('submit', function(e){ e.preventDefault(); fn(); });
}
wire('w-form', createWorld); wire('f-form', sendFeedback); wire('r-form', report);
load();
loadPublic();
loadNotices();
</script>";

    public static string Rules(WorldHostConfig config, string lang = PortalLocales.DefaultLang)
    {
        var t = PortalLocales.For(lang);

        // Single-sourced with GET /api/terms (the in-game rules screen) — see CommunityRules.
        string card = CommunityRules.HtmlCard(t.Lang);

        return Shell($"{t.T("rules.pageTitle")} — Blocks Beyond the Stars", $@"
<h1><span class='o'>{t.T("rules.pageTitle")}</span> <span class='sub'>(v{config.TermsVersion})</span></h1>
{card}
<p><a href='/{t.Query}'>{t.T("shell.back")}</a></p>", t.Lang, config);
    }

    /// <summary>Impressum (§5 DDG). Operator data comes from config so a SELF-HOSTED WorldHost never
    /// serves the project authors' identity; unset config renders an explicit "not configured" notice.
    /// The legal body itself stays German (the legally authoritative text for a German operator) —
    /// only the chrome and notices are localized.</summary>
    public static string Impressum(WorldHostConfig config, string lang = PortalLocales.DefaultLang)
    {
        var t = PortalLocales.For(lang);

        string name = System.Net.WebUtility.HtmlEncode(config.LegalName);
        string email = System.Net.WebUtility.HtmlEncode(config.LegalEmail);
        string address = string.Join("<br>", (config.LegalAddress ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => System.Net.WebUtility.HtmlEncode(part.Trim())));

        string operatorBlock = string.IsNullOrEmpty(name)
            ? $@"<p class='beta'>⚠ {t.T("legal.notConfigured")}</p>"
            : $@"<p><b>{name}</b><br>{address}</p>
                <p>E-Mail: <a href='mailto:{email}'>{email}</a></p>";

        return Shell("Impressum — Blocks Beyond the Stars", $@"
<h1>Impressum <span class='sub'>· {t.T("shell.legal")}</span></h1>
{(t.IsGerman ? string.Empty : $"<p class='hint'>{t.T("legal.germanOnly")}</p>")}
<div class='card'>
 <h2>Angaben gemäß § 5 DDG</h2>
 {operatorBlock}
</div>
<div class='card'>
 <h2>Haftung für Inhalte und Links</h2>
 <p>Die Inhalte dieser Seiten wurden mit größter Sorgfalt erstellt; für Richtigkeit, Vollständigkeit und
 Aktualität wird keine Gewähr übernommen. Von Spielern erstellte Inhalte (Weltnamen, Bauwerke, Chat)
 entstehen live — wir prüfen Meldungen und entfernen Verstöße, sobald wir davon Kenntnis erlangen.
 Für Inhalte externer Links sind ausschließlich deren Betreiber verantwortlich; zum Zeitpunkt der
 Verlinkung waren keine Rechtsverstöße erkennbar.</p>
</div>
<div class='card'>
 <h2>Urheberrecht · Open Source</h2>
 <p>Blocks Beyond the Stars ist ein Open-Source-Projekt: Der Quellcode steht unter der
 <b>AGPL-3.0-Lizenz</b> auf <a href='https://github.com/marceld23/BlocksBeyondTheStars'>GitHub</a>.
 Namen und Logos von „Blocks Beyond the Stars“ und „JuMaVe Games“ bleiben davon unberührt.</p>
</div>
<div class='card'>
 <h2>{t.T("legal.beta.title")}</h2>
 <p>{t.T("legal.beta.text")}</p>
</div>
<p><a href='/{t.Query}'>{t.T("shell.back")}</a></p>", t.Lang, config);
    }

    /// <summary>Datenschutzerklärung (DSGVO) — the German text is the legally authoritative one. In any
    /// other language the plain-language summary card moves to the top, so a visitor gets the essentials
    /// in their own language first, followed by the authoritative German text.</summary>
    public static string Privacy(WorldHostConfig config, string lang = PortalLocales.DefaultLang)
    {
        var t = PortalLocales.For(lang);

        string name = System.Net.WebUtility.HtmlEncode(config.LegalName);
        string email = System.Net.WebUtility.HtmlEncode(config.LegalEmail);
        string address = System.Net.WebUtility.HtmlEncode(config.LegalAddress);
        string controller = string.IsNullOrEmpty(name)
            ? $"<p class='beta'>⚠ {t.T("privacy.notConfigured")}</p>"
            : $"<p><b>{name}</b>, {address} — E-Mail: <a href='mailto:{email}'>{email}</a></p>";

        // German readers get the authoritative text first and the English summary as the appendix it has
        // always been; every other language gets its own summary up top.
        var summary = t.IsGerman ? PortalLocales.For("en") : t;
        string summaryCard = $@"
<div class='card' lang='{summary.Lang}'>
 <h2>{summary.T("privacy.summary.title")}</h2>
 <p>{summary.T("privacy.summary.text")}</p>
 <p>{summary.T("privacy.summary.reports")}</p>
 <p>{summary.T("privacy.summary.submissions")}</p>
 <p>{summary.T("privacy.summary.playtests")}</p>
 <p>{summary.T("privacy.summary.startcount")}</p>
 <p>{summary.T("privacy.summary.playtime")}</p>
</div>";

        string germanBody = $@"
<div class='card'>
 <h2>Kurz und ehrlich (für Kinder erklärt)</h2>
 <p>Wir wollen so wenig wie möglich über dich wissen: <b>keine E-Mail, kein echter Name, keine Werbung,
 kein Tracking.</b> Wir speichern nur deinen erfundenen Spielernamen, dein Passwort und deine Rettungscodes
 (verschlüsselt als Hash), deine Welten und deine Meldungen. Wenn du dein Konto löschst, ist alles davon weg.</p>
</div>
<div class='card'>
 <h2>1. Verantwortlicher</h2>
 {controller}
</div>
<div class='card'>
 <h2>2. Welche Daten wir verarbeiten</h2>
 <ul>
  <li><b>Konto:</b> selbst gewählter Kontoname, Passwort-Hash (PBKDF2 — das Passwort selbst wird nie
   gespeichert), Zeitpunkt der Regel-Zustimmung. Keine E-Mail-Adresse, kein Klarname.</li>
  <li><b>Rettungscodes:</b> Damit du ein vergessenes Passwort auch ohne E-Mail-Adresse zurücksetzen kannst,
   erhältst du Rettungscodes. Gespeichert wird von jedem Code nur ein Hash (PBKDF2 — der Code selbst wird nie
   gespeichert), zusammen mit dem Zeitpunkt seiner Erstellung und, sobald er eingelöst wurde, dem Zeitpunkt
   der Einlösung. Die Codes bleiben gespeichert, bis du neue Rettungscodes erzeugst (sie ersetzen dann die
   alten) oder dein Konto löschst; ein eingelöster Code bleibt bis dahin als verbraucht vermerkt und
   funktioniert nicht noch einmal.</li>
  <li><b>Welten &amp; Spielstände:</b> die von dir erstellten oder hochgeladenen Welten (Spieldaten).</li>
  <li><b>Meldungen &amp; Feedback:</b> von dir abgesendete „Spieler melden“-Einträge (gemeldeter Name,
   Kategorie, Text) sowie dein Spiel-Feedback („Feedback &amp; Ideen“, nur der Text).</li>
  <li><b>Fehlermeldungen aus dem Spiel (F1, im Browser F2) &amp; Entwickler-Antworten:</b> Schickst du eine
   Meldung aus dem Spiel heraus, landet sie in unserem Meldungs-Postfach (ein eigener Dienst, ebenfalls in
   Deutschland gehostet): dein eingetippter Text, technische Spieldaten (Spielversion, Plattform, dein
   Spielername in der Welt, Position und Spielwerte), ein Screenshot, falls du ihn mitschickst, und eine
   E-Mail-Adresse nur dann, wenn du sie freiwillig einträgst. Die Meldung trägt außerdem einen
   <b>Antwort-Schlüssel</b> — ein Einweg-Hash aus deiner Spielinstallation, nie dein Kontopasswort oder deine
   E-Mail —, damit eine Antwort der Entwickler genau das Spiel erreicht, das die Meldung geschickt hat.
   Antworten und Rückfragen werden dir im Spiel angezeigt; eine Antwort, die du dort eintippst, wird bei
   deiner Meldung gespeichert. Diese Meldungen hängen an deiner Spielinstallation, nicht an einem
   Portal-Konto.</li>
  <li><b>Einreichungen aus den Editoren:</b> Reichst du im Spiel etwas selbst Gemachtes ein (eine Textur, ein Schiff,
   eine Station oder Stadt, einen Charakter-Skin, einen HUD-Rahmen), speichern wir im selben Meldungs-Postfach das Werk mit Vorschaubild,
   seinen Namen und alle Texte darin (z.&nbsp;B. Beschriftungen), deinen Spitznamen (oder keinen), deine Notiz, die
   Spielversion und den anonymen Antwort-Schlüssel — keine E-Mail, kein echter Name, kein Standort. Mitgespeichert
   wird, dass du die drei Bestätigungen gegeben hast (selbst gemacht, Nutzung erlaubt, mindestens 16 oder Eltern
   einverstanden). Ein Mensch prüft jede Einreichung samt aller Texte von Hand. Übernommenes wird Teil des Spiels
   und mit ihm veröffentlicht; hast du einen Spitznamen angegeben, nennen wir ihn in den Credits.</li>
  <li><b>Testberichte (Testpilot-Seite, Desktop-Version):</b> Schließt du im Spiel einen Playtest-Auftrag ab und sendest
   den Bericht dazu, speichern wir im selben Meldungs-Postfach deine Antworten auf die Fragen des Auftrags, das Ergebnis
   jedes Schritts samt deiner kurzen Notiz, die Dauer, Spielversion und Plattform, deinen Spitznamen (oder keinen), deinen
   freien Text (falls du einen geschrieben hast) und den anonymen Antwort-Schlüssel — keine E-Mail, kein echter Name. Aus
   einer Welt gesendet, kommen dieselben technischen Spieldaten hinzu wie bei einer Fehlermeldung. Aus einem Editor kannst
   du freiwillig das Werk mitschicken, an dem du gerade arbeitest; es dient nur der Fehlersuche und wird nie ins Spiel
   übernommen. Die Aufträge selbst lädt das Spiel von diesem Postfach, wenn du die Testpilot-Seite öffnest — und, sobald
   du sie einmal geöffnet hast, auch beim Start des Spiels; diese Abfrage enthält keine Angaben über dich.</li>
  <li><b>Neuigkeiten und Startzählung (alle Spielversionen):</b> Beim Start lädt das Spiel seine Seite „Was ist neu?“
   von diesem Meldungs-Postfach und übermittelt dabei die Spielversion und die Plattform (Windows, Linux, Mac, Browser
   oder glitch.fun). Daraus zählen wir nur, wie oft das Spiel pro Tag, Version und Plattform gestartet wurde — ohne
   IP-Adresse, ohne Kennung, ohne Verknüpfung mit anderen Daten. Ein Neustart direkt nach einem Update im Spiel wird
   gesondert gezählt, nicht als neuer Start. Ist das Postfach nicht erreichbar, lädt das Spiel die Neuigkeiten von
   GitHub (siehe Abschnitt 4).</li>
  <li><b>Spielzeit (alle Spielversionen, abschaltbar):</b> Beim Beenden meldet das Spiel diesem Meldungs-Postfach, wie
   lange es lief (vom Start bis zum Beenden), zusammen mit Spielversion und Plattform. Im Browser meldet es das
   zusätzlich während des Spielens und beim Wechsel in einen anderen Tab, jeweils mit der bisherigen Dauer — eine
   spätere Meldung ersetzt die frühere, die Sitzung zählt also nur einmal —, und eine Pause von mehr als 30 Minuten im
   Hintergrund beendet die Sitzung. Kommt die Meldung nicht an (Absturz, keine Verbindung), schickt das Spiel die Dauer beim nächsten Start
   beim Laden der Neuigkeiten mit; bis dahin liegt sie nur auf deinem Gerät. Gespeichert werden nur Zählungen pro Tag,
   Version, Plattform und Dauerbereich (z.&nbsp;B. „15–30 Minuten“) und die gesamte Spielzeit — ohne IP-Adresse, ohne
   Kennung, ohne Verknüpfung mit anderen Daten. Abschalten lässt sich das in den Spiel-Einstellungen („Spielzeit anonym
   übermitteln“); dann meldet das Spiel keine Spielzeit mehr und löscht, was noch auf dem Gerät wartet.</li>
  <li><b>Sitzung:</b> ein zufälliges Sitzungs-Token im localStorage deines Browsers (kein Cookie,
   kein seitenübergreifendes Tracking). Wählst du eine Sprache, merkt sich ein einzelnes Cookie
   (<code>bbs_lang</code>) nur diese Einstellung.</li>
  <li><b>Technisch:</b> IP-Adressen kurzzeitig im Arbeitsspeicher zur Missbrauchs-Begrenzung (Rate-Limits)
   sowie in üblichen Server-Protokollen; keine Auswertung zu Werbezwecken, keine Weitergabe.</li>
 </ul>
 <p>Es werden keine Analyse-/Werbedienste, keine Social-Media-Einbindungen und keine externen Schriftarten
 geladen.</p>
</div>
<div class='card'>
 <h2>3. Zwecke und Rechtsgrundlagen</h2>
 <p>Verarbeitung zur Bereitstellung des Dienstes — Konto, Welten, Spielbetrieb (Art. 6 Abs. 1 lit. b DSGVO) —
 sowie zur Missbrauchsabwehr und Sicherheit — Rate-Limits, Protokolle, Meldungen/Sperren
 (Art. 6 Abs. 1 lit. f DSGVO). Die anonyme Startzählung und die Spielzeit dienen dazu, zu sehen, welche Spielversionen
 und Plattformen tatsächlich gespielt werden und wie lange (Art. 6 Abs. 1 lit. f DSGVO).</p>
</div>
<div class='card'>
 <h2>4. Hosting und Empfänger</h2>
 <p>Der Dienst läuft auf einem in Deutschland angemieteten Server. Es findet keine Übermittlung in
 Drittländer und kein Verkauf oder Teilen von Daten statt.</p>
 <p><b>GitHub:</b> Das Spiel selbst ruft außerdem Dateien aus seinem öffentlichen Quellcode-Verzeichnis bei
 <b>GitHub</b> (GitHub Inc., USA) ab: die Neuigkeiten („Was ist neu?“), wenn unser Postfach nicht erreichbar oder noch
 nicht auf dem neuesten Stand ist, und — bei der installierten Desktop-Version — die Liste der Spielversionen für die
 Update-Prüfung sowie beim Aktualisieren das Update selbst. Dabei sieht GitHub wie bei jedem Seitenabruf deine IP-Adresse; weitere Angaben über dich werden nicht
 übermittelt.</p>
 <p><b>KI-generierte Spieltexte:</b> Für kurze Texte von Spielfiguren (NSC-Begrüßungen, Missions-Texte)
 nutzen wir ein Sprachmodell bei <b>OVHcloud</b> (Europäische Union, „AI Endpoints“). Dorthin wird nur der
 spielbezogene Kontext des jeweiligen Moments übermittelt — z.&nbsp;B. dein <b>Spielername in der Welt</b>,
 der Name der Spielfigur und die Spielsituation. Es werden keine Kontodaten, Passwörter oder IP-Adressen
 übermittelt, dort wird kein Konto über dich geführt, und die Anfragen dienen allein der Text-Erzeugung
 (Art. 6 Abs. 1 lit. f DSGVO). Fällt der Dienst aus, nutzt das Spiel automatisch eingebaute Standard-Texte.</p>
</div>
<div class='card'>
 <h2>5. Speicherdauer und Löschung</h2>
 <ul>
  <li>Konto, Welten und Meldungen bleiben gespeichert, bis du dein Konto löschst — dafür gibt es den
   Button <b>„Konto löschen“</b> auf der Welten-Seite; damit werden Konto, Sitzungen, Rettungscodes, deine
   Meldungen und alle deine Welten samt Spielständen endgültig entfernt.</li>
  <li>Lange inaktive Welten werden nach etwa {config.ArchiveAfterMonths} Monaten archiviert (nicht gelöscht).</li>
  <li><b>Einreichungen</b> (Texturen, Schiffe, Stationen, Städte, Skins, HUD-Rahmen), die wir nicht ins Spiel übernehmen, löschen
   wir spätestens nach 12 Monaten automatisch (samt Bild, Dateien und Gesprächsverlauf). Übernommenes ist Teil des
   Spiels; auf Wunsch entfernen wir es mit der nächsten Version.</li>
  <li>Bei <b>Testberichten</b> löschen wir ein mitgeschicktes Werk spätestens nach 12 Monaten automatisch; der Bericht
   selbst (Antworten, Schritte, Gesprächsverlauf) bleibt wie eine Fehlermeldung, bis wir ihn löschen.</li>
  <li>Fehlermeldungen aus dem Spiel bleiben samt Gesprächsverlauf im Meldungs-Postfach, bis wir sie löschen —
   eine automatische Löschfrist gibt es derzeit nicht, und das Löschen des Portal-Kontos betrifft sie nicht.
   Möchtest du sie löschen lassen, schreib an die oben genannte E-Mail-Adresse und nenne den Titel der
   Meldung oder den Spielernamen, den du im Spiel verwendet hast.</li>
  <li>IP-bezogene Einträge in Rate-Limits liegen nur im Arbeitsspeicher; Server-Protokolle werden turnusmäßig überschrieben.</li>
 </ul>
</div>
<div class='card'>
 <h2>6. Deine Rechte</h2>
 <p>Du hast das Recht auf Auskunft, Berichtigung, Löschung, Einschränkung der Verarbeitung,
 Datenübertragbarkeit und Widerspruch (Art. 15–21 DSGVO) — schreib dazu einfach an die oben genannte
 E-Mail-Adresse. Außerdem kannst du dich bei einer Datenschutz-Aufsichtsbehörde beschweren, z.B. beim
 Landesbeauftragten für den Datenschutz und die Informationsfreiheit Rheinland-Pfalz.</p>
</div>";

        return Shell("Datenschutz — Blocks Beyond the Stars", $@"
<h1>Datenschutz<span class='o'>erklärung</span> <span class='sub'>· {t.T("privacy.pageTitle")}</span></h1>
{(t.IsGerman ? germanBody + summaryCard : summaryCard + germanBody)}
<p><a href='/{t.Query}'>{t.T("shell.back")}</a></p>", t.Lang, config);
    }

    /// <summary>The game logo as a compact self-contained inline SVG (mini block cluster + orbit ring,
    /// condensed from the per-instance PortalPage emblem) — the portal ships no static assets.</summary>
    private const string LogoSvg = @"<svg class='mark' viewBox='0 0 96 72' xmlns='http://www.w3.org/2000/svg' aria-hidden='true'>
<g><rect x='34' y='22' width='16' height='16' rx='2' fill='#2c7193'/><rect x='34' y='22' width='16' height='5' rx='2' fill='#46a4c6'/></g>
<g><rect x='48' y='25' width='16' height='16' rx='2' fill='#367e9f'/><rect x='48' y='25' width='16' height='5' rx='2' fill='#5cb6d6'/></g>
<g><rect x='26' y='34' width='16' height='16' rx='2' fill='#57c2e4'/><rect x='26' y='34' width='16' height='5' rx='2' fill='#8fe2ff'/></g>
<g><rect x='42' y='38' width='16' height='16' rx='2' fill='#3f97bb'/><rect x='42' y='38' width='16' height='5' rx='2' fill='#67c4e2'/></g>
<ellipse cx='48' cy='38' rx='42' ry='22' fill='none' stroke='#5fd7ff' stroke-opacity='.6' stroke-width='2'/>
<circle cx='90' cy='38' r='3.4' fill='#ff8c26'/>
</svg>";

    /// <summary>The header language picker. A <c>&lt;select&gt;</c> rather than the old DE/EN pill pair:
    /// fourteen languages no longer fit as a toggle, and a native select is the one control every phone
    /// browser renders well. It is a plain GET form, so it still works with JavaScript disabled (the
    /// <c>&lt;noscript&gt;</c> button) — the onchange handler only saves that extra click.</summary>
    private static string LanguageSwitcher(PortalText t)
    {
        var options = new System.Text.StringBuilder();
        foreach (var locale in PortalLocales.Supported)
        {
            string code = locale.Code();
            options.Append($"<option value='{code}' lang='{code}'{(code == t.Lang ? " selected" : string.Empty)}>")
                   .Append(System.Net.WebUtility.HtmlEncode(locale.NativeName()))
                   .Append("</option>");
        }

        return $@"<form class='langsw' method='get'>
<label class='lg' for='langsel'><span aria-hidden='true'>🌐</span><span class='sr'>{t.T("shell.language")}</span></label>
<select id='langsel' name='lang' onchange='this.form.submit()'>{options}</select>
<noscript><button type='submit'>{t.T("shell.languageApply")}</button></noscript>
</form>";
    }

    /// <summary>Every language as a plain link — the no-JavaScript path, and what a crawler follows.</summary>
    private static string FooterLanguages(PortalText t)
        => string.Join(" · ", PortalLocales.Supported.Select(locale =>
        {
            string code = locale.Code();
            string label = System.Net.WebUtility.HtmlEncode(locale.NativeName());
            return code == t.Lang
                ? $"<span class='cur' lang='{code}'>{label}</span>"
                : $"<a href='?lang={code}' lang='{code}'>{label}</a>";
        }));

    /// <summary>Shared page chrome, styled after the per-instance portal (dark starfield, cyan/orange):
    /// game-logo header, localized footer with the language switcher, and the shared error localization.
    /// Internal so the operator admin pages (<see cref="WorldHostAdminPages"/>) share the same look.</summary>
    internal static string Shell(
        string title, string body, string lang = PortalLocales.DefaultLang, WorldHostConfig? config = null)
    {
        var t = PortalLocales.For(lang);

        // Outbound link to the game's own website, per language. Opens in a new tab: leaving the portal
        // mid-session (signed in, a world possibly waking) would be the worse trade. Omitted when the
        // operator cleared the URLs — a self-hoster must not advertise someone else's site.
        string websiteLink = WebsiteUrl(config, t.Lang) is { Length: > 0 } url
            ? $"<a href='{System.Net.WebUtility.HtmlEncode(url)}' target='_blank' rel='noopener noreferrer'>{t.T("shell.website")} ↗</a> ·\n"
            : string.Empty;

        // Tell search engines the page exists in every language, instead of letting them index whichever
        // one the crawler's Accept-Language happened to ask for.
        string alternates = string.Concat(PortalLocales.Supported.Select(locale =>
            $"<link rel='alternate' hreflang='{locale.Code()}' href='?lang={locale.Code()}'>\n"))
            + $"<link rel='alternate' hreflang='x-default' href='?lang={PortalLocales.DefaultLang}'>";

        // Shared error localization: API errors carry a machine `code`, resolved client-side against the
        // map injected here — one flat table, for this page's language only.
        string errors = System.Text.Json.JsonSerializer.Serialize(
            ErrorCodes.ToDictionary(code => code, code => t.T("err." + code), StringComparer.Ordinal),
            ScriptJson);

        return $@"<!DOCTYPE html>
<html lang='{t.Lang}'>
<head>
<meta charset='utf-8'>
<meta name='viewport' content='width=device-width, initial-scale=1'>
<title>{System.Net.WebUtility.HtmlEncode(title)}</title>
<link rel='icon' type='image/x-icon' href='/favicon.ico'>
{alternates}
<style>
:root{{--cyan:#5fd7ff;--orange:#ff8c26;--line:#21304c}}
*{{box-sizing:border-box}}
body{{font-family:'Rajdhani','Segoe UI',system-ui,sans-serif;color:#dfe9f7;margin:0;padding:24px;min-height:100vh;
 background:radial-gradient(1100px 640px at 50% -12%,#15243f 0%,#070a12 58%),#070a12}}
main{{max-width:860px;margin:0 auto}}
header{{max-width:860px;margin:0 auto 6px;display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap}}
.langsw{{display:flex;align-items:center;gap:6px;flex:none}}
.langsw label.lg{{display:inline-block;margin:0;font-size:18px;line-height:1;cursor:pointer}}
.langsw select{{display:inline-block;width:auto;margin:0;padding:7px 10px;font-weight:600}}
.langsw button{{margin:0}}
/* Visually hidden but read out by assistive tech: the globe is the visible affordance, the word is the
   control's accessible name. */
.sr{{position:absolute;width:1px;height:1px;padding:0;margin:-1px;overflow:hidden;clip:rect(0 0 0 0);white-space:nowrap;border:0}}
.brand{{display:flex;align-items:center;gap:12px;text-decoration:none}}
.brand .mark{{width:64px;height:48px;flex:none}}
.brand .word{{font-size:20px;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:#eaf6ff;
 text-shadow:0 0 18px rgba(95,215,255,.5),0 0 3px rgba(95,215,255,.85)}}
.brand .word b{{color:var(--cyan);font-weight:700}}
h1{{font-weight:700;letter-spacing:.5px}} .o{{color:var(--orange)}} a{{color:var(--cyan)}}
.sub{{color:#9db2cf;font-size:.95rem}} .hint{{color:#9db2cf;font-size:.9rem}}
.cols{{display:flex;gap:16px;flex-wrap:wrap}} .cols .card{{flex:1 1 300px}}
.card{{background:#0d1526cc;border:1px solid var(--line);border-radius:12px;padding:16px 18px;margin:12px 0}}
.beta{{background:#3a260a;border:1px solid #7a5218;border-radius:10px;padding:10px 14px;margin:12px 0}}
.kids{{background:#0d2a38;border:1px solid #2e6f8a;border-radius:10px;padding:10px 14px;margin:12px 0}}
details{{margin:8px 0}} details summary{{cursor:pointer;color:var(--cyan)}}
input,select{{display:block;width:100%;margin:8px 0;padding:9px 10px;border-radius:8px;border:1px solid var(--line);
 background:#0a101d;color:#dfe9f7;font:inherit}}
input[type=checkbox]{{display:inline-block;width:auto;margin:0;padding:0}}
/* Every field carries a visible label (#574) — a placeholder alone vanishes the moment a kid starts
   typing, and repeated 'Account name' fields become indistinguishable in a screen reader's field list.
   The label classes below have their own layout, so they stay out of this rule. */
label:not(.consent):not(.up):not(.lg){{display:block;margin:10px 0 2px;font-size:.9rem;font-weight:600;color:#c3d3ea}}
/* Keyboard users must always see where they are — never remove this without a replacement. */
:focus-visible{{outline:3px solid var(--cyan);outline-offset:2px}}
[hidden]{{display:none!important}}
label.consent{{display:flex;align-items:flex-start;gap:9px;margin:10px 0;line-height:1.5}}
label.consent input[type=checkbox]{{flex:0 0 auto;margin-top:4px}}
button{{margin:6px 6px 0 0;padding:9px 16px;border-radius:8px;border:1px solid var(--cyan);background:#12335005;
 color:var(--cyan);font:inherit;font-weight:600;cursor:pointer}}
button:hover{{background:#1c4a6e55}} button.danger{{border-color:#e05c5c;color:#e05c5c}}
/* Actions that look like links but ARE buttons: an anchor pointing at the current fragment and doing all
   its work in script is announced as a link that goes nowhere, and Space does not trigger it. */
button.linky{{margin:0;padding:0;border:0;background:none;color:var(--cyan);font:inherit;
 text-decoration:underline;cursor:pointer;text-align:left}}
button.linky:hover{{background:none;color:#eaf6ff}}
label.up{{display:inline-block;margin:6px 6px 0 0;padding:9px 16px;border-radius:8px;border:1px solid var(--cyan);
 color:var(--cyan);font-weight:600;cursor:pointer}}
a.playnow,button.playnow{{display:inline-block;margin:8px 0 2px;padding:12px 22px;border-radius:10px;border:0;font-weight:700;font-size:16px;
 text-decoration:none;color:#fff;background:linear-gradient(180deg,#2f8fff,#1d68d8);box-shadow:0 8px 22px rgba(29,104,216,.45);cursor:pointer}}
a.playnow:hover,button.playnow:hover{{filter:brightness(1.08)}}
.solo{{border-color:#2f8fff;background:#0d1a33cc}} #solo-msg{{color:var(--orange);font-weight:600;min-height:1.2em;margin:6px 0}}
.st{{font-size:.8rem;padding:2px 10px;border-radius:10px;border:1px solid var(--line);vertical-align:middle}}
.st.running{{color:#7dff9e;border-color:#2e7d44}} .st.stopped{{color:#9db2cf}} .st.starting{{color:var(--orange);border-color:#7a5218}}
code{{background:#0a101d;border:1px solid var(--line);border-radius:6px;padding:1px 6px;word-break:break-all}}
#msg{{margin:10px 0;color:var(--orange);min-height:1.2em;font-weight:600}}
.spin{{display:inline-block;width:14px;height:14px;margin-right:8px;vertical-align:-2px;border:2px solid var(--line);border-top-color:var(--orange);border-radius:50%;animation:spin .7s linear infinite}}
@keyframes spin{{to{{transform:rotate(360deg)}}}}
ul{{line-height:1.6}}
.how ol{{margin:8px 0 4px;padding-left:22px;line-height:1.6}} .how li{{margin:4px 0}}
footer{{max-width:860px;margin:28px auto 0;padding-top:12px;border-top:1px solid var(--line);
 color:#9db2cf;font-size:.9rem;text-align:center}}
footer .lang{{display:block;margin-top:8px;line-height:1.9}}
footer .lang a{{margin:0 2px}} footer .lang .cur{{color:#dfe9f7;font-weight:700;margin:0 2px}}
</style>
<script>
// This page's language, handed on to links that leave for the browser client (/play reads ?lang=).
const PAGE_LANG = '{t.Lang}';
// Shared error localization: API errors carry a machine `code`, resolved against the table the server
// injected for THIS page's language. Ban reasons are operator-written free text, so `banned` keeps the
// original message.
window.bbsErr = function(j, fallback) {{
  var M = __ERRORS__;
  if (j && j.code === 'banned') {{ return j.error || fallback; }}
  var hit = j && j.code && M[j.code];
  return hit || ((j && j.error) || fallback);
}};
</script>
</head>
<body>
<header><a class='brand' href='/{t.Query}'>{LogoSvg}<span class='word'><b>Blocks</b> Beyond the Stars</span></a>
{LanguageSwitcher(t)}</header>
<main>{body}</main>
<footer>
{websiteLink}<a href='/rules{t.Query}'>{t.T("shell.rules")}</a> ·
<a href='/impressum{t.Query}'>{t.T("shell.legal")}</a> ·
<a href='/datenschutz{t.Query}'>{t.T("shell.privacy")}</a>
<span class='lang'>{FooterLanguages(t)}</span>
</footer>
</body>
</html>".Replace("__ERRORS__", errors);
    }
}
