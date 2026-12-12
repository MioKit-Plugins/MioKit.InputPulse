const formatter = new Intl.NumberFormat("zh-CN", { maximumFractionDigits: 1 });
export const number = (n) => formatter.format(n || 0);
export function duration(ms) {
  if (!ms) return "0 秒";
  if (ms < 1000) return number(ms) + " 毫秒";
  if (ms < 60000) return number(ms / 1000) + " 秒";
  return number(ms / 60000) + " 分钟";
}
export const buttons = {
  Left: "左键",
  Right: "右键",
  Middle: "中键",
  XButton1: "侧键 1",
  XButton2: "侧键 2",
};
export const tabs = [
  ["overview", "总览"],
  ["apps", "应用"],
  ["keyboard", "键盘"],
  ["mouse", "鼠标"],
  ["settings", "设置"],
];
const metrics = ["foreground", "active", "strokes", "clicks", "distance", "wheel"];
export function series(data, days) {
  if (!data.today) return [];
  const midnight = new Date(data.today + "T00:00:00");
  const rows = new Map(
    data.rows
      .filter((row) => row.bucket)
      .map((row) => [row.bucket + "/" + row.kind, row.value]),
  );
  const list = [];
  for (let i = 0; i < (days === 1 ? 24 : days); i++) {
    const from = new Date(midnight),
      end = new Date(midnight);
    if (days === 1) {
      from.setHours(i);
      end.setHours(i + 1);
    } else {
      from.setDate(from.getDate() + i - days + 1);
      end.setDate(end.getDate() + i - days + 2);
    }
    const bucket =
      ((from.getFullYear() * 100 + from.getMonth() + 1) * 100 +
        from.getDate()) *
        100 +
      (days === 1 ? i : 0);
    const covered =
      metrics.some((k) => rows.has(bucket + "/" + k)) ||
      data.spans.some(([a, b]) => a < end.getTime() && b > from.getTime());
    const label =
      days === 1
        ? ("0" + i).slice(-2) + ":00"
        : from.getMonth() + 1 + "/" + from.getDate();
    const entry = { label, covered };
    for (const k of metrics)
      entry[k] = rows.get(bucket + "/" + k) || 0;
    list.push(entry);
  }
  return list;
}
export function ranks(rows, mouse) {
  const dict = new Map();
  const kinds = mouse ? ["button", "buttonMs"] : ["key", "keyMs", "repeat"];
  for (const row of rows) {
    if (!kinds.includes(row.kind)) continue;
    if (!dict.has(row.code))
      dict.set(row.code, {
        code: row.code,
        label: mouse ? buttons[row.label] : row.label,
        count: 0,
        ms: 0,
        repeat: 0,
      });
    const field =
      row.kind === kinds[0] ? "count" : row.kind === kinds[1] ? "ms" : "repeat";
    dict.get(row.code)[field] += row.value;
  }
  return [...dict.values()];
}
// Windows virtual-key codes. Additional host keys are listed in the ranking.
export const layout = [
  [
    [27, "Esc"],
    [112, "F1"],
    [113, "F2"],
    [114, "F3"],
    [115, "F4"],
    [116, "F5"],
    [117, "F6"],
    [118, "F7"],
    [119, "F8"],
    [120, "F9"],
    [121, "F10"],
    [122, "F11"],
    [123, "F12"],
  ],
  [
    [192, "~"],
    ...[..."1234567890"].map((s) => [s.charCodeAt(0), s]),
    [189, "−"],
    [187, "="],
    [8, "退格", 1.7],
  ],
  [
    [9, "Tab", 1.4],
    ...[..."QWERTYUIOP"].map((s) => [s.charCodeAt(0), s]),
    [219, "["],
    [221, "]"],
    [220, "\\"],
  ],
  [
    [20, "Caps", 1.65],
    ...[..."ASDFGHJKL"].map((s) => [s.charCodeAt(0), s]),
    [186, ";"],
    [222, "'"],
    [13, "Enter", 1.85],
  ],
  [
    [160, "Shift", 2],
    ...[..."ZXCVBNM"].map((s) => [s.charCodeAt(0), s]),
    [188, ","],
    [190, "."],
    [191, "/"],
    [161, "Shift", 2],
  ],
  [
    [162, "Ctrl", 1.3],
    [91, "Win"],
    [164, "Alt"],
    [32, "空格", 6],
    [165, "Alt"],
    [92, "Win"],
    [163, "Ctrl", 1.3],
  ],
];

export function timeLabel(ms) {
  if (ms < 60000) return Math.floor(ms / 1000) + " 秒";
  const minutes = Math.floor(ms / 60000);
  if (minutes < 60) return minutes + " 分钟";
  return (
    Math.floor(minutes / 60) +
    " 小时" +
    (minutes % 60 ? " " + (minutes % 60) + " 分" : "")
  );
}
