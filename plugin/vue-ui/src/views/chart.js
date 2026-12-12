// A break in coverage must stay a break even when the line is smoothed.
export function segments(points, field, ceiling) {
  const paths = [];
  const step = 100 / points.length;
  const value = (i) => points[i]?.covered ? 100 - points[i][field] / ceiling * 100 : null;
  // Harmonic mean tangents keep the curve monotone between samples.
  function slope(i) {
    const prev = value(i - 1), curr = value(i), next = value(i + 1);
    if (prev == null) return next == null ? 0 : next - curr;
    if (next == null) return curr - prev;
    const a = curr - prev, b = next - curr;
    return a * b > 0 ? 2 * a * b / (a + b) : 0;
  }
  let part;
  points.forEach((p, index) => {
    if (!p.covered) {
      part = undefined;
      return;
    }
    const x = (index + 0.5) * step;
    const y = value(index);
    if (!part) {
      part = { start: x, end: x, y, d: "M" + x + " " + y };
      paths.push(part);
    } else {
      const dx = step / 3;
      const a = part.y + slope(index - 1) / 3;
      const b = y - slope(index) / 3;
      part.d += " C" + (part.end + dx) + " " + a + " " + (x - dx) + " " + b + " " + x + " " + y;
      part.y = y;
      part.end = x;
    }
  });
  return paths;
}

export function ceilingFor(value) {
  if (value <= 4) return 4;
  const magnitude = 10 ** Math.floor(Math.log10(value / 4));
  const tick = [1, 1.25, 1.5, 2, 2.5, 3, 4, 5, 6, 7.5, 8, 10]
    .find((n) => n * magnitude * 4 >= value);
  return Math.ceil((tick ?? 10) * magnitude) * 4;
}

export function interval(point) {
  if (!point.label.includes(":")) return point.label;
  const nextHour = Number(point.label.slice(0, 2)) + 1;
  return point.label + " – " + String(nextHour).padStart(2, "0") + ":00";
}
