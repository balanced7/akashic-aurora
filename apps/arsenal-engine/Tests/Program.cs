using System.Numerics;
using Arsenal.Engine.Animation;
using Arsenal.Engine.Cameras;
using Arsenal.Engine.Lifetime;

var tests = new List<(string Name, Action Run)>();
void Test(string name, Action run) => tests.Add((name, run));
void Assert(bool value, string message = "Assertion failed") { if (!value) throw new Exception(message); }
void Near(float a, float b, float tolerance = .0001f) => Assert(Math.Abs(a - b) <= tolerance, $"{a} != {b}");
void Reject(Action action) { try { action(); } catch (ArgumentException) { return; } throw new Exception("Expected invalid input rejection"); }
Vector3[] Box(Vector3 min, Vector3 max) => Enumerable.Range(0, 8).Select(i => new Vector3(
    (i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z)).ToArray();

Test("animation has the same result across refresh rates", () => {
    foreach (int hz in new[] { 30, 60, 144 }) {
        float value = -10;
        Vector3 vector = new(-10, 8, 3), target = new(4, -3, 0);
        for (int i = 0; i < hz * 3; i++) {
            value = Damping.Exponential(value, 4, 1f / hz, .8f);
            vector = Damping.Exponential(vector, target, 1f / hz, .8f);
        }
        Near(value, Damping.Exponential(-10, 4, 3, .8f));
        Assert(Vector3.Distance(vector, Damping.Exponential(new(-10, 8, 3), target, 3, .8f)) < .0001f);
    }
});
Test("animation pause is exact and long steps settle without overshoot", () => {
    Near(Damping.Exponential(1, 100, 0, .1f), 1, 0);
    Near(Damping.Exponential(1, 100, 1000, .1f), 100, 0);
    foreach (float dt in new[] { .001f, .01f, .1f, 1, 10 }) Assert(Damping.Exponential(5, -2, dt, .3f) is >= -2 and <= 5);
});
Test("animation rejects invalid clocks and values", () => {
    foreach (float bad in new[] { -1f, float.NaN, float.PositiveInfinity }) Reject(() => Damping.Exponential(0, 1, bad, .3f));
    foreach (float bad in new[] { 0f, -1, float.NaN, float.PositiveInfinity }) Reject(() => Damping.Exponential(0, 1, .1f, bad));
    Reject(() => Damping.Exponential(float.NaN, 0, 1, 1));
    Reject(() => Damping.Exponential(Vector3.Zero, new(float.NaN, 0, 0), 1, 1));
});
Test("finite animation endpoints remain finite even across the full float range", () => {
    foreach (float dt in new[] { .001f, 1, 1000 }) {
        float value = Damping.Exponential(float.MaxValue, -float.MaxValue, dt, 1);
        Assert(float.IsFinite(value), "Finite endpoints overflowed during damping");
        var vector = Damping.Exponential(new Vector3(float.MaxValue, 0, -float.MaxValue), new Vector3(-float.MaxValue, 1, float.MaxValue), dt, 1);
        Assert(float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z));
    }
});
Test("quintic transitions are bounded, symmetric and smooth at the ends", () => {
    Near(Easing.SmootherStep(-1), 0, 0); Near(Easing.SmootherStep(2), 1, 0);
    Near(Easing.SmootherStep(.5f), .5f, 0);
    float previous = 0;
    for (int i = 0; i <= 100; i++) {
        float t = i / 100f, value = Easing.SmootherStep(t);
        Assert(value >= previous - .000001f && value is >= 0 and <= 1); previous = value;
        Near(value + Easing.SmootherStep(1 - t), 1, .000002f);
    }
    Assert(Easing.SmootherStep(.001f) < .0000001f);
    Reject(() => Easing.SmootherStep(float.NaN));
});
Test("orbit uses documented Y-up orientation and world units", () => {
    var target = new Vector3(4, 5, 6);
    Assert(Vector3.Distance(OrbitCamera.Position(target, 0, 0, 10), new(4, 5, 16)) < .00001f);
    Assert(Vector3.Distance(OrbitCamera.Position(target, MathF.PI / 2, 0, 10), new(14, 5, 6)) < .00001f);
    Near(OrbitCamera.DirectionToEye(.7f, -.2f).Length(), 1);
    Reject(() => OrbitCamera.Position(target, 0, 0, 0));
    Reject(() => OrbitCamera.DirectionToEye(float.NaN, 0));
});

int projectionChecks = 0;
Test("arbitrary bounds fit independent view/projection matrices at all tested angles and aspects", () => {
    // A tall sculpture, a broad platform, and an off-center block: no piano dimensions.
    foreach (var bounds in new[] { (new Vector3(-2, -8, -1), new Vector3(2, 8, 1)),
        (new Vector3(-30, -1, -15), new Vector3(30, 1, 15)), (new Vector3(12, 3, -18), new Vector3(17, 9, -13)) })
    foreach (float aspect in new[] { .125f, .5625f, 1f, 1.77778f, 3.5f })
    foreach (float yaw in new[] { -2.3f, -.5f, 0, .8f, 2.8f })
    foreach (float elevation in new[] { -.4f, .4f, 1.48f })
    foreach (float shift in new[] { -.7f, 0, .44f, .7f }) {
        var points = Box(bounds.Item1, bounds.Item2);
        Vector3 target = new(1, 2, -3), direction = OrbitCamera.DirectionToEye(yaw, elevation);
        var lens = new PerspectiveLens(.6f, aspect, shift);
        float distance = PerspectiveFraming.RequiredDistance(points, target, direction, Vector3.UnitY, lens, minimumDistance: 2, minimumDepth: 1);
        Assert(distance >= 2 && float.IsFinite(distance));
        var eye = OrbitCamera.Position(target, yaw, elevation, distance);
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfView(.6f, aspect, .5f, distance + 100);
        projection.M32 = -shift;
        var transform = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY) * projection;
        foreach (var point in points) {
            var clip = Vector4.Transform(new Vector4(point, 1), transform);
            Assert(clip.W >= .9998f && Math.Abs(clip.X / clip.W) <= .9001f && Math.Abs(clip.Y / clip.W) <= .9001f && clip.Z / clip.W is > 0 and < 1,
                $"Bounds escaped: aspect={aspect}, yaw={yaw}, elevation={elevation}, shift={shift}, clip={clip}");
            projectionChecks++;
        }
    }
});
Test("framing is invariant under world translation and direction magnitude", () => {
    var points = Box(new(-3, -2, -4), new(7, 5, 9));
    var target = new Vector3(1, 3, 5); var direction = OrbitCamera.DirectionToEye(.6f, .5f);
    var lens = new PerspectiveLens(.7f, 1.6f, .2f);
    float distance = PerspectiveFraming.RequiredDistance(points, target, direction, Vector3.UnitY, lens);
    var offset = new Vector3(100, -50, 20);
    Near(distance, PerspectiveFraming.RequiredDistance(points.Select(p => p + offset).ToArray(), target + offset, direction * 7, Vector3.UnitY * 3, lens));
});
Test("framing keeps near points in front and honors minimum distance", () => {
    Vector3[] points = [new(0, 0, 10)]; var lens = new PerspectiveLens(.7f, 1);
    Near(PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, lens, minimumDepth: 2), 12);
    Near(PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, lens, minimumDistance: 50), 50);
});
Test("default framing always produces a usable orbit even when bounds lie ahead", () => {
    Vector3[] points = [new(0, 0, -10)];
    float distance = PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, new(.7f, 1));
    Assert(distance > 0, "Default fit returned a degenerate eye/target pair");
    var eye = OrbitCamera.Position(Vector3.Zero, 0, 0, distance);
    Assert(Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY).M44 == 1);
});
Test("large-coordinate fit conservatively preserves requested near depth", () => {
    Vector3[] points = [new(0, 0, 100000)];
    float distance = PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, new(.7f, 1));
    var eye = OrbitCamera.Position(Vector3.Zero, 0, 0, distance);
    float actualDepth = eye.Z - points[0].Z;
    Assert(actualDepth >= .001f, $"Required depth rounded away: {actualDepth}");
});
Test("unrepresentable camera positions are rejected", () => {
    Reject(() => OrbitCamera.Position(new(0, 0, float.MaxValue), 0, 0, float.MaxValue));
    Reject(() => OrbitCamera.Position(new(0, 0, 100000), 0, 0, .001f));
});
Test("framing rejects invalid lenses, empty bounds and singular orientation", () => {
    Vector3[] points = [Vector3.Zero]; var lens = new PerspectiveLens(.7f, 1);
    foreach (var bad in new[] { lens with { AspectRatio = 0 }, lens with { VerticalFovRadians = 0 }, lens with { VerticalFovRadians = MathF.PI },
        lens with { VerticalOffsetNdc = .9f }, lens with { VerticalOffsetNdc = float.NaN }, lens with { AspectRatio = float.PositiveInfinity } })
        Reject(() => PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, bad));
    Reject(() => PerspectiveFraming.RequiredDistance([], Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, lens));
    Reject(() => PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.Zero, Vector3.UnitY, lens));
    Reject(() => PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitY, Vector3.UnitY, lens));
    Reject(() => PerspectiveFraming.RequiredDistance([new(float.NaN, 0, 0)], Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, lens));
    Reject(() => PerspectiveFraming.RequiredDistance(points, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, lens, minimumDepth: 0));
});
Test("failed retirement retains resources and blocks submission until cleanup retry", () => {
    bool timeout=true;int released=0,validated=0;
    var scope=new RetirementScope(()=>{if(timeout)throw new TimeoutException("busy");},()=>validated++);
    var owner=new object();
    try{scope.Release(owner,()=>released++);throw new Exception("Expected retirement failure");}catch(TimeoutException){}
    Assert(released==0&&validated==0&&scope.PendingCount==1&&scope.Quiescing);
    timeout=false;scope.Release(owner,()=>released++);
    Assert(released==1&&validated==1&&scope.PendingCount==0&&scope.Quiescing,"Retry must not double release or resume a failed queue");
});
Test("validation and one failed release cannot skip the remaining owners", () => {
    bool timeout=true;var order=new List<string>();
    var scope=new RetirementScope(()=>{if(timeout)throw new TimeoutException();},()=>{order.Add("validation");throw new InvalidOperationException("bad command");});
    try{scope.Release(new object(),()=>{order.Add("capture");throw new IOException("release failed");});}catch(TimeoutException){}
    timeout=false;
    try{scope.Release(new object(),()=>order.Add("device"));throw new Exception("Expected aggregate failure");}
    catch(AggregateException error){Assert(error.InnerExceptions.Count==2);}
    Assert(order.SequenceEqual(new[]{"validation","capture","device"})&&scope.PendingCount==0);
});
Test("nested owner cleanup reuses the outer retirement proof", () => {
    int retired=0,validated=0,released=0;
    var scope=new RetirementScope(()=>retired++,()=>validated++);
    scope.Release(new object(),()=>scope.Release(new object(),()=>released++));
    Assert(retired==1&&validated==1&&released==1);
});
Test("constructor rollback preserves the primary exception and attempts all releases", () => {
    var primary=new InvalidDataException("shader is invalid");int released=0;
    Cleanup.Preserve(primary,()=>Cleanup.Run(()=>throw new IOException("release failed"),()=>released++));
    Assert(primary.Message=="shader is invalid"&&primary.Data["Cleanup failure"] is IOException&&released==1);
    var late=new TimeoutException("still executing");late.Data["Resource retirement pending"]=true;
    Cleanup.Preserve(primary,()=>throw late);
    Assert(primary.Data["Cleanup failure"] is AggregateException aggregate&&aggregate.InnerExceptions.Count==2);
    string report=Cleanup.Describe(primary);
    Assert(report.Contains("shader is invalid")&&report.Contains("release failed")&&report.Contains("still executing")&&report.Contains("ownership was retained"));
});
Test("engine assembly has no piano, graphics or platform dependency", () => {
    var references = typeof(OrbitCamera).Assembly.GetReferencedAssemblies();
    Assert(references.All(r => r.Name!.StartsWith("System.", StringComparison.Ordinal)), string.Join(", ", references.Select(r => r.Name)));
});

int failed = 0;
foreach (var (name, run) in tests) { try { run(); Console.WriteLine("PASS " + name); } catch (Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed; {projectionChecks} independently projected bound corners");
return failed == 0 ? 0 : 1;
