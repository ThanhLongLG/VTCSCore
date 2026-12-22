const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const scripts = path.join(__dirname, "..", "BaoCaoDACS", "wwwroot", "js");
const context = vm.createContext({
    document: { addEventListener() {} },
    addEventListener() {},
    console
});
context.window = context;
for (const file of ["ui-feedback.js", "Truycapvaochamdiem.js"]) {
    vm.runInContext(fs.readFileSync(path.join(scripts, file), "utf8"), context);
}

assert.equal(context.escapeHtml(null), "");
assert.equal(context.escapeHtml(0), "0");
assert.equal(context.escapeHtml("Võ sinh Nguyễn"), "Võ sinh Nguyễn");

const payload = `"><img src=x onerror='alert(1)'>`;
const athlete = { hoTen: payload, clb: payload };
const match = Object.fromEntries(
    ["matchId", "hangcan", "date", "sanDau", "vongdau", "trongtai"].map(key => [key, payload]));
const rendered = {
    createAthleteCard: context.createAthleteCard(athlete, "blue"),
    createPerformanceAthlete: context.createPerformanceAthlete(athlete, "performance"),
    createweaponAthlete: context.createweaponAthlete(athlete, "weapon"),
    creatteamAthlete: context.creatteamAthlete(athlete, "team"),
    createMatchHtml: context.createMatchHtml(match)
};
for (const [name, html] of Object.entries(rendered)) {
    assert.ok(!html.includes("<img"), `${name} renders user text as HTML`);
    assert.ok(html.includes("&#60;img"), `${name} lost the user text`);
}

console.log("escape-html: ok");
