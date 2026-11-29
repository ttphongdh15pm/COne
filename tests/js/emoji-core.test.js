// Run with: node --experimental-detect-module --test tests/js/
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import * as core from "../../src/COne.Web/wwwroot/js/cone-emoji-core.js";

const rows = JSON.parse(readFileSync(new URL("../../src/COne.Web/wwwroot/emoji/emoji-data.json", import.meta.url), "utf8"));
const index = core.load(rows);

test("the bundled data has groups, names in both languages and skin tones", () => {
    assert.ok(index.emoji.length > 1500);
    assert.ok(core.groups(index).size >= 8);
    const wave = index.byUnicode.get("👋");
    assert.equal(wave.en, "waving hand");
    assert.notEqual(wave.vi, wave.en);
    assert.equal(wave.skins.length, 5);
});

test("search finds emoji by English and Vietnamese words, with or without accents", () => {
    assert.equal(core.search(index, "thumbs up")[0].unicode, "👍");
    const vietnamese = core.search(index, "cười").map(e => e.unicode);
    assert.ok(vietnamese.includes("😀"));
    assert.deepEqual(core.search(index, "cuoi").map(e => e.unicode), vietnamese);
    assert.deepEqual(core.search(index, "   "), []);
});

test("typing :smi suggests :smile: and a full code resolves", () => {
    const suggestions = core.suggest(index, "smile");
    assert.equal(suggestions[0].code, "smile");
    assert.equal(suggestions[0].item.unicode, "😄");
    assert.ok(core.suggest(index, "smi").length > 1);
    assert.deepEqual(core.suggest(index, "s"), []);
    assert.deepEqual(core.suggest(index, "no spaces"), []);
    assert.equal(core.byShortcode(index, "+1").unicode, "👍");
    assert.equal(core.byShortcode(index, "not-an-emoji"), null);
});

test("skin tones apply only to emoji that have them", () => {
    const wave = index.byUnicode.get("👋");
    assert.equal(core.withTone(wave, 0), "👋");
    assert.equal(core.withTone(wave, 5), "👋🏿");
    const grin = index.byUnicode.get("😀");
    assert.equal(core.withTone(grin, 3), "😀");
});

test("recently used keeps the newest first without duplicates", () => {
    let recent = [];
    for (let i = 0; i < core.RECENT_LIMIT + 5; i++) {
        recent = core.remember(recent, String(i));
    }
    recent = core.remember(recent, String(core.RECENT_LIMIT + 2));
    assert.equal(recent.length, core.RECENT_LIMIT);
    assert.equal(recent[0], String(core.RECENT_LIMIT + 2));
    assert.equal(new Set(recent).size, recent.length);
    assert.deepEqual(core.parseRecent("not json"), []);
    assert.deepEqual(core.parseRecent('["😀", 3]'), ["😀"]);
});
