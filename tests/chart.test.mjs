import { test } from "node:test";
import assert from "node:assert/strict";
import { ceilingFor, interval, segments } from "../plugin/vue-ui/src/views/chart.js";
import { series } from "../plugin/vue-ui/src/views/statistics.js";

test("distinguishes a recorded zero, missing coverage, and legacy input", () => {
  const start = new Date("2026-12-12T03:00:00").getTime();
  const points = series({
    today: "2026-12-12",
    spans: [[start, start + 3600000]],
    rows: [{ bucket: 2026121205, kind: "strokes", value: 8 }],
  }, 1);
  assert.equal(points.length, 24);
  assert.equal(points[3].covered, true);
  assert.equal(points[3].strokes, 0);
  assert.equal(points[4].covered, false);
  assert.equal(points[5].covered, true);
  assert.equal(points[5].strokes, 8);
  assert.equal(interval(points[23]), "23:00 – 24:00");
});

test("weekly and monthly ticks keep the local calendar across a year boundary", () => {
  const data = {
    today: "2027-01-02", spans: [],
    rows: [{ bucket: 2026123100, kind: "foreground", value: 240000 }],
  };
  for (const days of [7, 30]) {
    const points = series(data, days);
    assert.equal(points.length, days);
    assert.equal(points.at(-3).label, "12/31");
    assert.equal(points.at(-3).foreground, 240000);
    assert.equal(interval(points.at(-1)), "1/2");
  }
});

test("smooth paths stop at a gap and keep isolated samples", () => {
  const points = [0, 4, 9, null, 3].map((n) => ({ covered: n !== null, clicks: n ?? 0 }));
  const paths = segments(points, "clicks", 10);
  assert.equal(paths.length, 2);
  assert.equal(paths[0].start, 10);
  assert.equal(paths[0].end, 50);
  assert.equal(paths[1].start, 90);
  assert.equal(paths[1].end, 90);
  assert.equal(paths[1].y, 70);
  assert.deepEqual(segments([], "clicks", 10), []);
});

test("chart scales fit all data and have four evenly spaced integer ticks", () => {
  for (const max of [0, 1, 4, 5, 21, 58, 100, 9999, 40000, 19332384.7]) {
    const limit = ceilingFor(max);
    assert.ok(limit > 0 && limit >= max);
    assert.equal(limit % 4, 0);
  }
});
