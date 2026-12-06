<#
    Movement measurement for scenario scripts (S13). Dot-source after ScenarioHelpers.ps1:
        . (Join-Path $PSScriptRoot 'S13Helpers.ps1')

    Start-Recording / Stop-Recording drive the games' "record" bridge command (NitroxClient/Debuggers/Bridge/BridgeRecorder.cs):
    per-frame samples (wall clock, position, rotation, local position relative to a second object, rigidbody velocity,
    replicator latency/buffer, pawn handle) plus state-change events. Both games run on this PC, so their tracks share a
    clock and can be compared sample by sample. The maths is in C# (Add-Type) because PowerShell loops are too slow for
    a few thousand samples.
#>

if (-not ('S13Track' -as [type])) {
    Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

public sealed class S13Event
{
    public double Ms;
    public int Frame;
    public string Key;
    public string Value;
    public override string ToString() { return Frame + " " + Key + "=" + Value; }
}

public sealed class S13Track
{
    public string Name;
    public string[] Fields;
    public double[][] Rows;
    public List<S13Event> Events = new List<S13Event>();
    /// <summary>Time column used for comparisons, in milliseconds.</summary>
    public string TimeField = "ms";

    public int Count { get { return Rows.Length; } }

    public int Col(string field)
    {
        int index = Array.IndexOf(Fields, field);
        if (index < 0) { throw new ArgumentException("No field " + field); }
        return index;
    }

    public double[] Column(string field)
    {
        int c = Col(field);
        return Rows.Select(r => r[c]).ToArray();
    }

    public double[] Times { get { return Column(TimeField); } }

    public static S13Track Parse(string json)
    {
        int pos = 0;
        Dictionary<string, object> root = (Dictionary<string, object>)ParseValue(json, ref pos);
        S13Track track = new S13Track();
        track.Name = (string)root["name"];
        track.Fields = ((List<object>)root["fields"]).Cast<string>().ToArray();
        track.Rows = ((List<object>)root["rows"]).Select(row => ((List<object>)row).Select(v => v == null ? double.NaN : (double)v).ToArray()).ToArray();
        foreach (object e in (List<object>)root["events"])
        {
            List<object> list = (List<object>)e;
            track.Events.Add(new S13Event { Ms = (double)list[0], Frame = (int)(double)list[1], Key = (string)list[2], Value = (string)list[3] });
        }
        return track;
    }

    private static object ParseValue(string s, ref int i)
    {
        SkipWs(s, ref i);
        char c = s[i];
        if (c == '{')
        {
            Dictionary<string, object> obj = new Dictionary<string, object>();
            i++;
            SkipWs(s, ref i);
            if (s[i] == '}') { i++; return obj; }
            while (true)
            {
                SkipWs(s, ref i);
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                i++; // :
                obj[key] = ParseValue(s, ref i);
                SkipWs(s, ref i);
                if (s[i++] == '}') { return obj; }
            }
        }
        if (c == '[')
        {
            List<object> list = new List<object>();
            i++;
            SkipWs(s, ref i);
            if (s[i] == ']') { i++; return list; }
            while (true)
            {
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (s[i++] == ']') { return list; }
            }
        }
        if (c == '"') { return ParseString(s, ref i); }
        if (s.Substring(i, Math.Min(4, s.Length - i)) == "null") { i += 4; return null; }
        if (s.Substring(i, Math.Min(4, s.Length - i)) == "true") { i += 4; return 1.0; }
        if (s.Substring(i, Math.Min(5, s.Length - i)) == "false") { i += 5; return 0.0; }
        int start = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) { i++; }
        return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static string ParseString(string s, ref int i)
    {
        StringBuilder b = new StringBuilder();
        i++; // opening quote
        while (s[i] != '"')
        {
            if (s[i] == '\\') { i++; }
            b.Append(s[i++]);
        }
        i++;
        return b.ToString();
    }

    private static void SkipWs(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) { i++; }
    }
}

public static class S13Analysis
{
    private static bool At(double[] times, double[][] rows, int cx, double t, out double[] v)
    {
        v = null;
        int n = times.Length;
        if (n == 0 || t < times[0] || t > times[n - 1]) { return false; }
        int lo = 0, hi = n - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (times[mid] <= t) { lo = mid; } else { hi = mid; }
        }
        double span = times[hi] - times[lo];
        double f = span > 0 ? (t - times[lo]) / span : 0;
        v = new double[3];
        for (int k = 0; k < 3; k++)
        {
            v[k] = rows[lo][cx + k] + (rows[hi][cx + k] - rows[lo][cx + k]) * f;
        }
        return !double.IsNaN(v[0]);
    }

    private static double Dist(double[] a, double[] b)
    {
        double dx = a[0] - b[0], dy = a[1] - b[1], dz = a[2] - b[2];
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static double[] Vec(double[] row, int c) { return new[] { row[c], row[c + 1], row[c + 2] }; }

    private static double Percentile(List<double> values, double p)
    {
        if (values.Count == 0) { return double.NaN; }
        List<double> sorted = values.OrderBy(x => x).ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(p * sorted.Count))];
    }

    private static double R(double value, int digits) { return Math.Round(value, digits); }

    /// <summary>
    ///     Frame-rate statistics of a track between two times (ms, the track's time field).
    /// </summary>
    public static Dictionary<string, object> Frames(S13Track track, double from, double to)
    {
        double[] t = track.Times;
        List<double> dts = new List<double>();
        for (int i = 1; i < t.Length; i++)
        {
            if (t[i] >= from && t[i] <= to) { dts.Add(t[i] - t[i - 1]); }
        }
        return new Dictionary<string, object>
        {
            { "frames", dts.Count },
            { "fps", dts.Count > 0 ? R(1000.0 / dts.Average(), 1) : 0 },
            { "dtP95Ms", R(Percentile(dts, 0.95), 1) },
            { "dtMaxMs", dts.Count > 0 ? R(dts.Max(), 1) : 0 }
        };
    }

    /// <summary>
    ///     Compares the observer's track of an object with the owner's (the game that simulates it), both world positions
    ///     ("px".."pz"), over [from, to] of the observer's clock. Lag = the time shift that best aligns the tracks (the
    ///     replication delay); residual = what remains after the shift (shape error: stutter, jumps, drift); per-frame
    ///     checks compare each observer frame's step with the owner's step over the same (shifted) interval.
    /// </summary>
    public static Dictionary<string, object> Compare(S13Track owner, S13Track observer, double from, double to, double maxLagMs)
    {
        double[] to_ = owner.Times;
        double[] tr = observer.Times;
        int ox = owner.Col("px");
        int rx = observer.Col("px");
        List<int> idx = new List<int>();
        for (int i = 0; i < tr.Length; i++)
        {
            if (tr[i] >= from && tr[i] <= to && !double.IsNaN(observer.Rows[i][rx])) { idx.Add(i); }
        }
        Dictionary<string, object> result = new Dictionary<string, object>();
        result["observerFrames"] = idx.Count;
        if (idx.Count < 10) { result["error"] = "too few observer samples"; return result; }

        double bestLag = double.NaN, bestRms = double.MaxValue;
        for (double lag = 0; lag <= maxLagMs; lag += 2)
        {
            double sum = 0;
            int n = 0;
            foreach (int i in idx)
            {
                double[] o;
                if (!At(to_, owner.Rows, ox, tr[i] - lag, out o)) { continue; }
                double d = Dist(Vec(observer.Rows[i], rx), o);
                sum += d * d;
                n++;
            }
            if (n < idx.Count / 2) { continue; }
            double rms = Math.Sqrt(sum / n);
            if (rms < bestRms) { bestRms = rms; bestLag = lag; }
        }
        result["lagMs"] = bestLag;

        List<double> residual = new List<double>();
        List<double> instant = new List<double>();
        int moving = 0, stalls = 0, jumps = 0, reversals = 0;
        List<string> notes = new List<string>();
        double stepErrSq = 0, ownerPath = 0, ownerTime = 0, maxStepErr = 0;
        for (int k = 0; k < idx.Count; k++)
        {
            int i = idx[k];
            double[] r = Vec(observer.Rows[i], rx);
            double[] o0;
            if (At(to_, owner.Rows, ox, tr[i], out o0)) { instant.Add(Dist(r, o0)); }
            double[] o;
            if (double.IsNaN(bestLag) || !At(to_, owner.Rows, ox, tr[i] - bestLag, out o)) { continue; }
            residual.Add(Dist(r, o));
            if (k == 0 || idx[k - 1] != i - 1) { continue; }
            double[] rPrev = Vec(observer.Rows[i - 1], rx);
            double[] oPrev;
            if (!At(to_, owner.Rows, ox, tr[i - 1] - bestLag, out oPrev)) { continue; }
            double step = Dist(r, rPrev);
            double expected = Dist(o, oPrev);
            ownerPath += expected;
            ownerTime += tr[i] - tr[i - 1];
            if (expected < 0.005) { continue; }
            moving++;
            double err = step - expected;
            stepErrSq += err * err;
            maxStepErr = Math.Max(maxStepErr, Math.Abs(err));
            bool stall = step < 0.25 * expected;
            bool jump = step > 2 * expected + 0.01;
            if (stall) { stalls++; }
            if (jump) { jumps++; }
            if ((stall || jump) && notes.Count < 12)
            {
                notes.Add(string.Format(CultureInfo.InvariantCulture, "{0}@{1:0}ms(step {2:0.000}/{3:0.000} buf {4} lat {5:0.000} dt {6:0.0})", stall ? "stall" : "jump", tr[i] - from, step, expected,
                    observer.Rows[i][observer.Col("buf")], observer.Rows[i][observer.Col("maxLat")], tr[i] - tr[i - 1]));
            }
            double dot = (r[0] - rPrev[0]) * (o[0] - oPrev[0]) + (r[1] - rPrev[1]) * (o[1] - oPrev[1]) + (r[2] - rPrev[2]) * (o[2] - oPrev[2]);
            if (dot < 0) { reversals++; }
        }
        result["ownerSpeed"] = ownerTime > 0 ? R(ownerPath / ownerTime * 1000.0, 2) : 0;
        result["residualRms"] = residual.Count > 0 ? R(Math.Sqrt(residual.Select(x => x * x).Average()), 3) : double.NaN;
        result["residualP95"] = R(Percentile(residual, 0.95), 3);
        result["residualMax"] = residual.Count > 0 ? R(residual.Max(), 3) : double.NaN;
        result["instantMean"] = instant.Count > 0 ? R(instant.Average(), 3) : double.NaN;
        result["instantMax"] = instant.Count > 0 ? R(instant.Max(), 3) : double.NaN;
        result["movingFrames"] = moving;
        result["stallFrames"] = stalls;
        result["jumpFrames"] = jumps;
        result["reverseFrames"] = reversals;
        result["stepErrRms"] = moving > 0 ? R(Math.Sqrt(stepErrSq / moving), 4) : 0;
        result["stepErrMax"] = R(maxStepErr, 4);
        result["firstStallsJumps"] = string.Join(" ", notes);
        return result;
    }

    /// <summary>
    ///     Smoothness of one track on its own: per-frame step compared with the mean of its neighbours' steps
    ///     (a constant-speed path has equal steps per unit time). For the owner's own rendering as a baseline.
    /// </summary>
    public static Dictionary<string, object> Smoothness(S13Track track, string field, double from, double to)
    {
        double[] t = track.Times;
        int c = track.Col(field);
        List<double> speeds = new List<double>();
        List<int> rows = new List<int>();
        for (int i = 1; i < t.Length; i++)
        {
            if (t[i] < from || t[i] > to || t[i] <= t[i - 1] || double.IsNaN(track.Rows[i][c]) || double.IsNaN(track.Rows[i - 1][c])) { continue; }
            speeds.Add(Dist(Vec(track.Rows[i], c), Vec(track.Rows[i - 1], c)) / (t[i] - t[i - 1]) * 1000.0);
            rows.Add(i);
        }
        int stalls = 0, jumps = 0, moving = 0;
        List<double> rel = new List<double>();
        for (int k = 2; k < speeds.Count - 2; k++)
        {
            double around = (speeds[k - 2] + speeds[k - 1] + speeds[k + 1] + speeds[k + 2]) / 4;
            if (around < 0.2) { continue; }
            moving++;
            rel.Add(Math.Abs(speeds[k] - around) / around);
            if (speeds[k] < 0.25 * around) { stalls++; }
            if (speeds[k] > 2 * around) { jumps++; }
        }
        return new Dictionary<string, object>
        {
            { "movingFrames", moving },
            { "meanSpeed", speeds.Count > 0 ? R(speeds.Average(), 2) : 0 },
            { "speedDevRelP95", R(Percentile(rel, 0.95), 3) },
            { "stallFrames", stalls },
            { "jumpFrames", jumps }
        };
    }

    /// <summary>
    ///     How far a vector column (e.g. "lx" = local position in the sub) strays from its first value, and its range per axis.
    /// </summary>
    public static Dictionary<string, object> Drift(S13Track track, string field, double from, double to)
    {
        double[] t = track.Times;
        int c = track.Col(field);
        double[] first = null;
        double max = 0;
        double[] min = { double.MaxValue, double.MaxValue, double.MaxValue };
        double[] maxv = { double.MinValue, double.MinValue, double.MinValue };
        int n = 0;
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] < from || t[i] > to || double.IsNaN(track.Rows[i][c])) { continue; }
            double[] v = Vec(track.Rows[i], c);
            if (first == null) { first = v; }
            max = Math.Max(max, Dist(v, first));
            for (int k = 0; k < 3; k++) { min[k] = Math.Min(min[k], v[k]); maxv[k] = Math.Max(maxv[k], v[k]); }
            n++;
        }
        Dictionary<string, object> result = new Dictionary<string, object> { { "samples", n } };
        if (n == 0) { return result; }
        result["first"] = first.Select(x => R(x, 3)).ToArray();
        result["maxDistFromFirst"] = R(max, 3);
        result["min"] = min.Select(x => R(x, 3)).ToArray();
        result["max"] = maxv.Select(x => R(x, 3)).ToArray();
        return result;
    }

    /// <summary>
    ///     Distance between two tracks' vector columns at the same time (e.g. a passenger's local position in the sub as
    ///     their own game has it vs. as the partner's game shows their body), after the best time shift.
    /// </summary>
    public static Dictionary<string, object> CompareField(S13Track a, string fieldA, S13Track b, string fieldB, double from, double to, double maxLagMs)
    {
        double[] ta = a.Times;
        double[] tb = b.Times;
        int ca = a.Col(fieldA);
        int cb = b.Col(fieldB);
        List<int> idx = new List<int>();
        for (int i = 0; i < tb.Length; i++)
        {
            if (tb[i] >= from && tb[i] <= to && !double.IsNaN(b.Rows[i][cb])) { idx.Add(i); }
        }
        Dictionary<string, object> result = new Dictionary<string, object> { { "samples", idx.Count } };
        if (idx.Count < 5) { return result; }
        double bestLag = 0, bestRms = double.MaxValue;
        for (double lag = 0; lag <= maxLagMs; lag += 5)
        {
            double sum = 0;
            int n = 0;
            foreach (int i in idx)
            {
                double[] v;
                if (!At(ta, a.Rows, ca, tb[i] - lag, out v)) { continue; }
                double d = Dist(Vec(b.Rows[i], cb), v);
                sum += d * d;
                n++;
            }
            if (n < idx.Count / 2) { continue; }
            double rms = Math.Sqrt(sum / n);
            if (rms < bestRms) { bestRms = rms; bestLag = lag; }
        }
        List<double> err = new List<double>();
        foreach (int i in idx)
        {
            double[] v;
            if (At(ta, a.Rows, ca, tb[i] - bestLag, out v)) { err.Add(Dist(Vec(b.Rows[i], cb), v)); }
        }
        result["lagMs"] = bestLag;
        result["rms"] = err.Count > 0 ? R(Math.Sqrt(err.Select(x => x * x).Average()), 3) : double.NaN;
        result["p95"] = R(Percentile(err, 0.95), 3);
        result["max"] = err.Count > 0 ? R(err.Max(), 3) : double.NaN;
        return result;
    }

    /// <summary>
    ///     Min/mean/max of a scalar column, or of a vector column's length when vector is true.
    /// </summary>
    public static Dictionary<string, object> Stats(S13Track track, string field, double from, double to, bool vector)
    {
        double[] t = track.Times;
        int c = track.Col(field);
        List<double> values = new List<double>();
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] < from || t[i] > to || double.IsNaN(track.Rows[i][c])) { continue; }
            double[] row = track.Rows[i];
            values.Add(vector ? Math.Sqrt(row[c] * row[c] + row[c + 1] * row[c + 1] + row[c + 2] * row[c + 2]) : row[c]);
        }
        Dictionary<string, object> result = new Dictionary<string, object> { { "samples", values.Count } };
        if (values.Count == 0) { return result; }
        result["min"] = R(values.Min(), 4);
        result["mean"] = R(values.Average(), 4);
        result["max"] = R(values.Max(), 4);
        return result;
    }

    /// <summary>
    ///     How a walk feels, from a local-position column (e.g. "lx", the player relative to the sub or base): input held
    ///     from inputOn to inputOff (ms), then a jump at jumpAt. Speeds are horizontal (x, z of that frame) and measured over
    ///     a 100 ms window, so they don't depend on how often the position changes; the per-frame steps are what the screen
    ///     shows (stallShare: frames that didn't move while walking at speed; FIX_SPEC S13b).
    /// </summary>
    public static Dictionary<string, object> Walk(S13Track track, string field, double inputOn, double inputOff, double jumpAt, double jumpEnd)
    {
        double[] t = track.Times;
        double[][] rows = track.Rows;
        int c = track.Col(field);
        Func<double, double> speedAt = time =>
        {
            double[] a, b;
            if (!At(t, rows, c, time, out b) || !At(t, rows, c, time - 100, out a)) { return double.NaN; }
            double dx = b[0] - a[0], dz = b[2] - a[2];
            return Math.Sqrt(dx * dx + dz * dz) / 0.1;
        };
        double[] origin;
        At(t, rows, c, inputOn, out origin);
        // First frame that moved 1 cm from where the walk started: the bridge applies the input a frame or two after inputOn
        double start = double.NaN;
        for (int i = 0; i < t.Length && origin != null; i++)
        {
            if (t[i] < inputOn || t[i] > inputOff) { continue; }
            double dx = rows[i][c] - origin[0], dz = rows[i][c + 2] - origin[2];
            if (Math.Sqrt(dx * dx + dz * dz) > 0.01) { start = t[i]; break; }
        }
        List<double> steady = new List<double>();
        for (double time = start + 600; time <= inputOff; time += 10)
        {
            double s = speedAt(time);
            if (!double.IsNaN(s)) { steady.Add(s); }
        }
        double top = Percentile(steady, 0.5);
        double t90 = double.NaN;
        for (double time = start; time <= inputOff; time += 5)
        {
            if (speedAt(time) >= 0.9 * top) { t90 = time - start; break; }
        }
        double[] atOff, rest;
        double stop = double.NaN;
        if (At(t, rows, c, inputOff, out atOff) && At(t, rows, c, Math.Min(jumpAt, inputOff + 1400), out rest))
        {
            stop = Math.Sqrt(Math.Pow(rest[0] - atOff[0], 2) + Math.Pow(rest[2] - atOff[2], 2));
        }
        double[] beforeJump;
        double apex = double.NaN;
        if (At(t, rows, c, jumpAt, out beforeJump))
        {
            double highest = beforeJump[1];
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] >= jumpAt && t[i] <= jumpEnd && rows[i][c + 1] > highest) { highest = rows[i][c + 1]; }
            }
            apex = highest - beforeJump[1];
        }
        // Per-frame horizontal steps while at speed
        int moving = 0, still = 0;
        for (int i = 1; i < t.Length; i++)
        {
            if (t[i] < start + 600 || t[i] > inputOff) { continue; }
            double dx = rows[i][c] - rows[i - 1][c], dz = rows[i][c + 2] - rows[i - 1][c + 2];
            moving++;
            if (Math.Sqrt(dx * dx + dz * dz) < 0.001) { still++; }
        }
        Dictionary<string, object> frames = Frames(track, start, inputOff);
        return new Dictionary<string, object>
        {
            { "topSpeed", R(top, 3) },
            { "t90Ms", R(t90, 0) },
            { "stopDist", R(stop, 3) },
            { "jumpApex", R(apex, 3) },
            { "steadyFrames", moving },
            { "stallShare", moving > 0 ? R((double)still / moving, 3) : double.NaN },
            { "fps", frames["fps"] }
        };
    }

    /// <summary>
    ///     Share of frames in which a column (e.g. "px", the world position) didn't move between from and to: for a camera
    ///     carried by a moving sub, what the screen shows (FIX_SPEC S13b).
    /// </summary>
    public static Dictionary<string, object> StillFrames(S13Track track, string field, double from, double to)
    {
        double[] t = track.Times;
        int c = track.Col(field);
        int frames = 0, still = 0, first = -1, last = -1;
        for (int i = 1; i < t.Length; i++)
        {
            if (t[i] < from || t[i] > to) { continue; }
            frames++;
            if (first < 0) { first = i; }
            last = i;
            if (Dist(Vec(track.Rows[i], c), Vec(track.Rows[i - 1], c)) < 0.001) { still++; }
        }
        Dictionary<string, object> result = Frames(track, from, to);
        result["stallShare"] = frames > 0 ? R((double)still / frames, 3) : double.NaN;
        result["moved"] = first >= 0 ? R(Dist(Vec(track.Rows[first], c), Vec(track.Rows[last], c)), 2) : 0;
        return result;
    }

    /// <summary>
    ///     Clock check: the smallest positive step of the wall-clock column (its resolution) and the median offset between
    ///     the wall clock and the performance counter (equal across games when both clocks are shared by the processes).
    /// </summary>
    public static Dictionary<string, object> Clock(S13Track track)
    {
        double[] ms = track.Column("ms");
        double[] qpc = track.Column("qpc");
        double[] rt = track.Column("rt");
        List<double> steps = new List<double>();
        List<double> rtSteps = new List<double>();
        int sameMs = 0, sameRt = 0;
        for (int i = 1; i < ms.Length; i++)
        {
            double d = ms[i] - ms[i - 1];
            if (d > 0) { steps.Add(d); } else { sameMs++; }
            double r = (rt[i] - rt[i - 1]) * 1000.0;
            if (r > 0) { rtSteps.Add(r); } else { sameRt++; }
        }
        List<double> offsets = ms.Zip(qpc, (a, b) => a - b).ToList();
        return new Dictionary<string, object>
        {
            { "msMinStep", steps.Count > 0 ? R(steps.Min(), 3) : 0 },
            { "framesWithSameMs", sameMs },
            { "rtMinStepMs", rtSteps.Count > 0 ? R(rtSteps.Min(), 3) : 0 },
            { "framesWithSameRt", sameRt },
            { "msMinusQpcMedian", R(Percentile(offsets, 0.5), 1) },
            { "msMinusQpcSpread", offsets.Count > 0 ? R(offsets.Max() - offsets.Min(), 1) : 0 },
            { "frames", ms.Length }
        };
    }
}
'@
}

function Start-Recording {
    param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string]$Target, [string]$RelativeTo)
    $command = "record start $Name $Target"
    if ($RelativeTo) { $command += " $RelativeTo" }
    Invoke-Bridge $Player $command | Out-Null
}

function Stop-Recording {
    param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Name, [string]$SaveTo)
    $json = Invoke-Bridge $Player "record stop $Name" -TimeoutSeconds 120
    if ($SaveTo) { Set-Content -LiteralPath $SaveTo -Value $json -Encoding utf8 }
    [S13Track]::Parse($json)
}

<#
    The movement clock of a game: TimeManager.RealTimeElapsed, the world's active play time in seconds, which movement
    snapshots are stamped with (the "rt" column of a recording). Read through a short recording of the local player.
#>
function Get-MovementClock {
    param([Parameter(Mandatory)][string]$Player)
    Start-Recording $Player 'movementClock' 'player'
    Start-Sleep -Milliseconds 500
    $rt = (Stop-Recording $Player 'movementClock').Column('rt')
    if ($rt.Length -eq 0) { throw "$Player recorded no frames" }
    $rt[-1]
}

<#
    MULTINAUGHTICA_SPEC M6: makes the scenario's own world -Seconds older. Saves it, closes everything, adds -Seconds to
    its active play time (WorldData.json, GameData.StoryTiming.RealTimeElapsed: what TimeService.ActiveTime is loaded
    from, the movement clock) and to the Aurora's explosion time on that clock (AuroraRealExplosionTime, so the ship isn't
    treated as exploded), then starts it again from that save and the players rejoin. Game time (ElapsedSeconds) stays,
    so no story timer fires. Only for a scenario's throw-away world, never a player's save.
#>
function Set-ScenarioWorldAge {
    param([Parameter(Mandatory)][string]$SaveName, [Parameter(Mandatory)][string[]]$Players, [Parameter(Mandatory)][double]$Seconds)
    $worldData = Join-Path (Join-Path (Get-NitroxRig).SavesDir $SaveName) 'WorldData.json'
    $before = (Get-Item $worldData -ErrorAction SilentlyContinue).LastWriteTimeUtc
    Invoke-Bridge 'server' 'save' | Out-Null
    $saved = Wait-Until { (Get-Item $worldData -ErrorAction SilentlyContinue).LastWriteTimeUtc -gt $before } -TimeoutSeconds 60
    if (-not $saved) { throw "The server didn't write $worldData" }
    Start-Sleep -Seconds 3
    # -Stop waits until they are gone, so a save at shutdown can't overwrite the change.
    & (Join-Path $script:RepoRoot 'tools\dual-client.ps1') -Stop | Out-Null

    $inv = [Globalization.CultureInfo]::InvariantCulture
    # Edited as text: a round trip through ConvertFrom-Json/ConvertTo-Json could reorder "$type" keys or reformat numbers.
    $text = [IO.File]::ReadAllText($worldData)
    foreach ($key in 'RealTimeElapsed', 'AuroraRealExplosionTime') {
        $found = [regex]::Matches($text, '"' + $key + '"\s*:\s*(-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)')
        if ($found.Count -ne 1) {
            # The Aurora's time can be null; the play time must be there, once
            if ($key -eq 'RealTimeElapsed') { throw "Expected one $key in $worldData, found $($found.Count)" }
            continue
        }
        $number = $found[0].Groups[1]
        $old = [double]::Parse($number.Value, $inv)
        $new = ($old + $Seconds).ToString('R', $inv)
        $text = $text.Substring(0, $number.Index) + $new + $text.Substring($number.Index + $number.Length)
        Write-Host "  $key $($number.Value) -> $new s"
    }
    [IO.File]::WriteAllText($worldData, $text)
    Start-ScenarioGames -Players $Players -SaveName $SaveName -KeepSave
}

function Format-Result {
    param($Result)
    ($Result.GetEnumerator() | ForEach-Object {
        $value = if ($_.Value -is [array]) { '(' + (($_.Value | ForEach-Object { ([double]$_).ToString('0.###', [Globalization.CultureInfo]::InvariantCulture) }) -join ' ') + ')' }
                 elseif ($_.Value -is [double]) { ([double]$_.Value).ToString('0.####', [Globalization.CultureInfo]::InvariantCulture) }
                 else { "$($_.Value)" }
        "$($_.Key)=$value"
    }) -join ' '
}

function Show-Events {
    param([S13Track]$Track, [string[]]$Keys)
    foreach ($e in $Track.Events) {
        if (-not $Keys -or $Keys -contains $e.Key) { Write-Host "    [$($Track.Name)] frame $($e.Frame) $($e.Key) = $($e.Value)" }
    }
}
