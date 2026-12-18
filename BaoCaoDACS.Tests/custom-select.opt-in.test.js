const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const queriedSelectors = [];
class FakeElement {}
class FakeMutationObserver {
    observe() {}
}

const document = {
    readyState: "complete",
    body: {},
    addEventListener() {},
    querySelectorAll(selector) {
        queriedSelectors.push(selector);
        return [];
    }
};

const script = fs.readFileSync(
    path.join(__dirname, "..", "BaoCaoDACS", "wwwroot", "js", "custom-select.js"),
    "utf8"
);

vm.runInNewContext(script, {
    document,
    Element: FakeElement,
    MutationObserver: FakeMutationObserver,
    window: { requestAnimationFrame() {} },
    Event: class Event {}
});

assert.deepEqual(
    queriedSelectors,
    ["select[data-vct-select]"],
    "Only selects that explicitly opt in may be enhanced."
);
