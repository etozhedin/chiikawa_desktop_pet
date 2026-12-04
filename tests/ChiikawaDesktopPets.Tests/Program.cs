using ChiikawaDesktopPets.Core;
using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;

static Simulation CreateSimulation(int seed)
{
    var simulation = new Simulation();
    simulation.Characters.Add(new Character("test-walker", "Walker", seed));
    simulation.Characters.Add(new Character("test-glider", "Glider", seed + 1)
    { Physics = new() { Glide = true }, Movement = PetSettings.MomongaDefaults() });
    return simulation;
}

int passed = 0, failed = 0;
void Test(string name, Action action)
{
    try { action(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); }
}
static void Assert(bool value, string message = "Assertion failed") { if (!value) throw new Exception(message); }
static void Near(double actual, double expected, double epsilon = .001) => Assert(Math.Abs(actual - expected) < epsilon, $"Expected {expected}, got {actual}");
static Platform Floor(double y = 400) => new(1, 0, 0, 600, y, 0, y, true);
static Character Standing(string name = "Usagi") => new(name, 10) { X = 300, Y = 400, Grounded = true, Support = Floor() };
var empty = Array.Empty<Platform>();
Test("Gravity accelerates a falling character", () => { var p = new Character("Usagi", 1); PhysicsEngine.Step(p, empty, 1000, .02); Near(p.Vy, 20); Near(p.Y, .4); });
Test("Upward jump leaves support", () => { var p = Standing(); PhysicsEngine.Jump(p, 400); Near(p.Vy, -400); Assert(!p.Grounded && p.Support is null && p.State == PetState.Jump); });
Test("Cannot jump again while airborne", () => { var p = new Character("Usagi", 1) { Vy = 100 }; PhysicsEngine.Jump(p, 400); Near(p.Vy, 100); });
Test("Swept collision prevents tunneling", () => { var p = new Character("Usagi", 1) { X = 200, Y = 390, Vy = 1000 }; PhysicsEngine.Step(p, [Floor()], 1000, .05); Near(p.Y, 400); Assert(p.Grounded && p.State == PetState.Land); });
Test("Jump passes upward through platform", () => { var p = new Character("Usagi", 1) { X = 200, Y = 405, Vy = -500 }; PhysicsEngine.Step(p, [Floor()], 1000, .02); Assert(p.Y < 400 && !p.Grounded); });
Test("Earliest swept platform wins", () => { var p = new Character("Usagi", 1) { X = 200, Y = 380, Vy = 1000 }; PhysicsEngine.Step(p, [Floor(410), Floor(400)], 1000, .05); Near(p.Y, 400); });
Test("No landing outside horizontal bounds", () => { var p = new Character("Usagi", 1) { X = 700, Y = 390, Vy = 1000 }; PhysicsEngine.Step(p, [Floor()], 1000, .03); Assert(!p.Grounded); });
Test("Moving horizontally off an edge starts falling", () => { var p = Standing(); p.X = 599; p.Vx = 160; PhysicsEngine.Step(p, [Floor()], 1000, .02); Assert(!p.Grounded && p.Y > 400); });
Test("Standing on platform does not sink", () => { var p = Standing(); for (int i = 0; i < 600; i++) PhysicsEngine.Step(p, [Floor()], 1100, 1.0 / 60); Near(p.Y, 400); });
Test("Moving platform carries pet", () => { var p = Standing(); var moved = new Platform(1, 0, 50, 650, 440, 50, 440); PhysicsEngine.Step(p, [moved], 1100, .01); Near(p.X, 350); Near(p.Y, 440); });
Test("Occlusion segment change preserves window support", () => { var p = Standing(); PhysicsEngine.Step(p, [new(1, 2, 200, 500, 400, 0, 400)], 1100, .01); Assert(p.Grounded); Near(p.X, 300); });
Test("Removed support starts a fall", () => { var p = Standing(); PhysicsEngine.Step(p, empty, 1100, .02); Assert(!p.Grounded && p.State == PetState.Fall); });
Test("Huge platform jumps release rather than teleport", () => { var p = Standing(); PhysicsEngine.Step(p, [new(1, 0, 1000, 1600, 100, 1000, 100)], 1100, .02); Near(p.X, 300); Assert(!p.Grounded); });
Test("Momonga glides with capped descent", () => { var p = new Character("Glider", 1) { Vy = 300, Physics = new() { Glide = true } }; PhysicsEngine.Step(p, empty, 1100, .02); Near(p.Vy, 190); });
Test("Drag freezes physics", () => { var p = Standing(); p.BeginDrag(); PhysicsEngine.Step(p, [Floor()], 1100, .02); Near(p.Y, 400); Assert(p.IsGrabbed); });
Test("Release resets velocity and resumes gravity", () => { var p = Standing(); p.BeginDrag(); p.Y = 100; p.EndDrag(); PhysicsEngine.Step(p, [Floor()], 1100, .02); Assert(p.Y > 100 && p.State == PetState.Fall); });
Test("Invisible pets do not simulate", () => { var p = new Character("Usagi", 1) { Visible = false }; PhysicsEngine.Step(p, empty, 1100, .02); Near(p.Y, 0); });
Test("Fixed step is cadence independent", () => { var a = new FixedStepClock(); var b = new FixedStepClock(); int ac = 0, bc = 0; for (int i = 0; i < 60; i++) ac += a.Advance(1.0/60); for (int i = 0; i < 30; i++) bc += b.Advance(1.0/30); Assert(ac == 60 && bc == 60); });
Test("Long suspension is discarded", () => { var clock = new FixedStepClock(); Assert(clock.Advance(3600) == 0); Assert(clock.Advance(1.0/60) == 1); });
Test("Catch-up work is bounded", () => { var clock = new FixedStepClock(); Assert(clock.Advance(.2) == 8); Assert(clock.DroppedSeconds > 0); });
Test("Invalid delta is ignored", () => { var clock = new FixedStepClock(); Assert(clock.Advance(double.NaN) == 0 && clock.Advance(-1) == 0); });
Test("Negative monitor coordinates remain valid", () => { var p = new Character("Usagi", 1) { X = -500, Y = 400 }; Assert(!PhysicsEngine.RecoverToScreens(p, [new(-1920, 0, 0, 1040)])); Near(p.X, -500); });
Test("Disconnected monitor recovers visible pet", () => { var p = new Character("Usagi", 1) { X = -1000, Y = 1400 }; Assert(PhysicsEngine.RecoverToScreens(p, [new(0, 0, 1920, 1040)])); Assert(p.X > 0 && p.Y <= 1040); });
Test("No displays is harmless", () => { var p = Standing(); Assert(!PhysicsEngine.RecoverToScreens(p, [])); });
Test("State transition resets state time", () => { var p = Standing(); p.TickTimers(2); p.SetState(PetState.Sleep); Near(p.StateTime, 0); });
Test("Repeated state preserves animation time", () => { var p = Standing(); p.SetState(PetState.Idle); p.TickTimers(1); p.SetState(PetState.Idle); Near(p.StateTime, 1); });
Test("Behavior respects decision and jump cooldown", () => { var p = Standing(); p.SetState(PetState.Idle); p.DecisionTime = 3; p.JumpCooldown = 5; BehaviorEngine.Step(p, new("Momonga", 1) { X = 1000 }, [Floor()], new(), .1); Assert(p.State == PetState.Idle); Near(p.JumpCooldown, 4.9); });
Test("Usagi personality is faster and more active", () => { var s = new PetSettings(); Assert(s.Usagi.RunSpeed > s.Momonga.RunSpeed && s.Usagi.JumpChance > s.Momonga.JumpChance && s.Usagi.IdleMax < s.Momonga.IdleMax); });
Test("Settings clamp invalid numeric inputs", () => { var s = new PetSettings { CharacterScale = double.NaN, Gravity = -1, RenderFps = 500, Usagi = new() { WalkSpeed = 900, RunSpeed = -2, IdleMin = 50, IdleMax = 1 } }; s.Validate(); Near(s.CharacterScale, 1); Near(s.Gravity, 200); Assert(s.EffectiveFps == 30); Assert(s.Usagi.RunSpeed >= s.Usagi.WalkSpeed && s.Usagi.IdleMax >= s.Usagi.IdleMin); });
Test("Invalid enum and null profiles recover", () => { var s = new PetSettings { PerformanceMode = (PerformanceMode)90, Usagi = null!, Momonga = null! }; s.Validate(); Assert(s.PerformanceMode == PerformanceMode.Balanced && s.Usagi is not null && s.Momonga is not null); });
Test("Performance modes change limits immediately", () => { var s = new PetSettings(); s.SetMode(PerformanceMode.Active); Assert(s.EffectiveFps == 60); s.SetMode(PerformanceMode.Eco); Assert(s.EffectiveFps == 15 && s.Activity < 1); });
Test("Settings survive JSON roundtrip", () => { var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"); try { var s = new PetSettings { CharacterScale = 1.3, ShowMomonga = false }; SettingsStore.Save(path, s); var loaded = SettingsStore.Load(path); Near(loaded.CharacterScale, 1.3); Assert(!loaded.ShowMomonga); } finally { File.Delete(path); } });
Test("Corrupted settings use safe defaults", () => { var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"); try { File.WriteAllText(path, "{broken"); Assert(SettingsStore.Load(path).PerformanceMode == PerformanceMode.Balanced); } finally { File.Delete(path); } });
Test("Missing settings do not crash", () => Assert(SettingsStore.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")).ShowUsagi));
Test("Loop animation advances without physics", () => { var player = new AnimationPlayer(); var clip = new AnimationClip(); player.Update(PetState.Walk, clip, 0); player.Update(PetState.Walk, clip, .21); Assert(player.Frame == 2); player.Update(PetState.Walk, clip, .21); Assert(player.Frame == 0); });
Test("Nonloop animation holds final frame", () => { var player = new AnimationPlayer(); var clip = new AnimationClip { Loop = false }; player.Update(PetState.Land, clip, 0); for (int i = 0; i < 10; i++) player.Update(PetState.Land, clip, .1); Assert(player.Frame == 3 && player.Finished); });
Test("Climb frames follow traveled distance and reverse during descent", () =>
{
    var clip = new AnimationClip { FrameCount = 6, FrameDuration = .11, ClimbCycleDistance = 36 };
    var player = new AnimationPlayer();
    for (var frame = 0; frame < 6; frame++)
    {
        var travel = frame * 6 + .1;
        player.Update("ClimbUp", clip, .22, clip.ClimbPlaybackTime(travel, descending: false));
        Assert(player.Frame == frame);
        player.Update("ClimbDown", clip, .22, clip.ClimbPlaybackTime(travel, descending: true));
        Assert(player.Frame == 5 - frame);
    }
    player.Update("ClimbUp", clip, .22, clip.ClimbPlaybackTime(36.1, descending: false));
    Assert(player.Frame == 0);
});
Test("Changing animation resets playback", () => { var player = new AnimationPlayer(); var clip = new AnimationClip(); player.Update(PetState.Walk, clip, 0); player.Update(PetState.Walk, clip, .2); player.Update(PetState.Idle, clip, .1); Assert(player.Frame == 0); });
Test("Invalid manifest is rejected", () => { bool threw = false; try { new AnimationManifest().Validate(512,1280); } catch (InvalidDataException) { threw = true; } Assert(threw); });
Test("Corner animation contacts deserialize and require one finite anchor per frame", () =>
{
    var manifest = AnimationManifest.Parse("""{"animations":{"PullUp":{"sheet":"climb.clip.png","frameCount":3,"contactAnchors":[{"x":74,"y":75},{"x":68,"y":106},{"x":19.2,"y":120}]}}}""");
    var clip = manifest.Animations["PullUp"];
    Assert(AnimationManifest.ValidClip("PullUp", clip));
    Near(clip.ContactAnchors![2].X, 19.2);
    clip.ContactAnchors = [new(74, 75)];
    Assert(!AnimationManifest.ValidClip("PullUp", clip));
    clip.ContactAnchors = [new(74, 75), new(double.NaN, 106), new(19.2, 120)];
    Assert(!AnimationManifest.ValidClip("PullUp", clip));
});
Test("Large physics delta is clamped", () => { var p = new Character("Usagi", 1); PhysicsEngine.Step(p, empty, 1000, 100); Assert(p.Y < 3); });
Test("Seeded simulations are reproducible", () => { var a = CreateSimulation(123); var b = CreateSimulation(123); a.Characters[0].X=b.Characters[0].X=300; a.Characters[1].X=b.Characters[1].X=450; for (int i=0;i<1000;i++) { a.Advance(1.0/30,[Floor()],new()); b.Advance(1.0/30,[Floor()],new()); } Near(a.Characters[0].X,b.Characters[0].X); Near(a.Characters[1].Y,b.Characters[1].Y); Assert(a.Characters[0].State == b.Characters[0].State); });
Test("Simulation handles a ten-minute autonomous run", () => { var sim = CreateSimulation(8); sim.Characters[0].X=200; sim.Characters[1].X=450; var s=new PetSettings(); var floor=new[]{Floor()}; for(int i=0;i<36000;i++) { sim.Advance(1.0/60,floor,s); PhysicsEngine.RecoverToScreens(sim.Characters[0],[new(0,0,600,400)]); PhysicsEngine.RecoverToScreens(sim.Characters[1],[new(0,0,600,400)]); } Assert(double.IsFinite(sim.Characters[0].X) && double.IsFinite(sim.Characters[1].Y)); });
Test("Air control steers with bounded acceleration", () => { var p = new Character("Usagi", 1) { X=100, Y=100, AirTargetX=300 }; BehaviorEngine.Step(p,new("Momonga",2){Visible=false},empty,new(),.01); Near(p.Vx,2.4); });
Test("Landing clears air-control target", () => { var p = new Character("Usagi",1) {X=200,Y=390,Vy=1000,AirTargetX=400}; PhysicsEngine.Step(p,[Floor()],1000,.03); Assert(p.AirTargetX is null && p.Grounded); });
Test("Custom animation identifiers, fallback chains and shared playback", () =>
{
    var manifest = AnimationManifest.Parse("""{"animations":{"Idle":{"frameCount":1},"DanceTogether":{"frameCount":4}},"fallbacks":{"Missing":"DanceTogether","Cycle":"Cycle"}}""");
    manifest.Validate(512, 128);
    Assert(manifest.Resolve("Missing") == "DanceTogether" && manifest.Resolve("Cycle") == "Idle");
    var a = new AnimationPlayer(); var b = new AnimationPlayer(); var clip = manifest.Animations["DanceTogether"];
    a.Update("DanceTogether", clip, 0, .25); b.Update("DanceTogether", clip, .15, .25);
    Assert(a.Frame == 2 && b.Frame == 2);
});
Test("Three pets synchronize and enforce a shared cooldown", () =>
{
    var pets = new[] { Standing(), Standing("Momonga"), Standing("Other") };
    pets[1].X += 20; pets[2].X += 30;
    var engine = new InteractionSystem(); var rule = new InteractionDefinition { Participants = 3, Probability = 1, Duration = .4, Cooldown = 2 };
    engine.Step(pets, [rule], .01, true);
    Assert(pets[0].Interaction is not null && ReferenceEquals(pets[0].Interaction, pets[2].Interaction));
    engine.Step(pets, [rule], .6, true);
    Assert(pets.All(p => p.Interaction is null));
    engine.Step(pets, [rule], 2, true);
    Assert(pets.All(p => p.Interaction is not null));
});
Test("Mouse priority interrupts an interruptible group for every participant", () =>
{
    var pets = new[] { Standing(), Standing("Momonga") };
    var greet = new InteractionDefinition { Probability = 1, Duration = 4 };
    var click = new InteractionDefinition { Id = "click", Trigger = "mouse", Participants = 1, Probability = 1, Priority = 20 };
    var engine = new InteractionSystem(); engine.Step(pets, [click, greet], .01, true);
    Assert(pets[1].Interaction is not null);
    pets[0].PointerTrigger = "mouse";
    engine.Step(pets, [click, greet], .6, true);
    Assert(pets[0].Interaction?.Priority == 20 && pets[1].Interaction is null);
});
Test("Noninterruption and physical grab cancel a synchronized group correctly", () =>
{
    var pets = new[] { Standing(), Standing("Momonga") };
    var greet = new InteractionDefinition { Probability = 1, Duration = 4, Interruptible = false };
    var click = new InteractionDefinition { Id = "click", Trigger = "mouse", Participants = 1, Probability = 1, Priority = 20 };
    var engine = new InteractionSystem(); engine.Step(pets, [click, greet], .01, true);
    pets[0].PointerTrigger = "mouse"; engine.Step(pets, [click, greet], .6, true);
    Assert(pets[0].Interaction?.Priority == 10);
    pets[0].BeginDrag(); engine.Step(pets, [click, greet], .01, true);
    Assert(pets[1].Interaction is null && pets[0].IsGrabbed);
});
Test("Climb, hang and pull-up complete onto a visible window top", () =>
{
    var pet = new Character("Usagi", 1) { X = 97, Y = 270 };
    var edge = new WindowEdge(5, true, 100, 200, 450, 200);
    var top = new Platform(5, 0, 100, 350, 200, 100, 200);
    Assert(ClimbingSystem.Attach(pet, edge));
    var sawHang = false; var sawPull = false;
    for (var i = 0; i < 180 && !pet.Grounded; i++)
    {
        ClimbingSystem.Step(pet, [edge], [top], FixedStepClock.Step);
        sawHang |= pet.State == PetState.HangOnLedge; sawPull |= pet.State == PetState.PullUp;
    }
    Assert(sawHang && sawPull && pet.Grounded && pet.Support == top && pet.Attachment is null);
    Near(pet.Y, top.Top);
});
Test("A moving side preserves attachment and missing edges release it", () =>
{
    var pet = new Character("Usagi", 1) { X = 97, Y = 300 };
    var edge = new WindowEdge(5, true, 100, 200, 450, 200);
    Assert(ClimbingSystem.Attach(pet, edge)); var x = pet.X;
    Assert(ClimbingSystem.Step(pet, [edge with { X = 120, Top = 215, Bottom = 465, WindowTop = 215 }], [], .01));
    Near(pet.X, x + 20); Near(pet.Y, 315 - pet.ClimbSpeed * .01);
    Assert(!ClimbingSystem.Step(pet, [], [], .01) && pet.Attachment is null && pet.State == PetState.DropDown);
    PhysicsEngine.Step(pet, [], 1100, .01); Assert(pet.Vy > 0);
});
Test("Climb down begins smoothly and releases at the bottom", () =>
{
    var pet = new Character("Usagi", 1) { X = 110, Y = 200 };
    var edge = new WindowEdge(5, true, 100, 200, 260, 200);
    Assert(ClimbingSystem.Attach(pet, edge, true)); Near(pet.Y, 200); Near(pet.X, 110);
    for (var i = 0; i < 150 && pet.Attachment is not null; i++) ClimbingSystem.Step(pet, [edge], [], FixedStepClock.Step);
    Assert(pet.Attachment is null && pet.State == PetState.DropDown && pet.Y > 300);
});
Test("Grab release settles onto nearby support or falls", () =>
{
    var pet = Standing(); pet.BeginDrag(); pet.Y = 398;
    PhysicsEngine.Release(pet, [Floor()]); Assert(pet.Grounded && pet.State == PetState.Land); Near(pet.Y, 400);
    pet.BeginDrag(); pet.Y = 300; PhysicsEngine.Release(pet, [Floor()]);
    Assert(!pet.Grounded && pet.State == PetState.Fall); Near(pet.Y, 300);
});
Test("Jump planner skips unreachable windows and floor", () =>
{
    var pet = Standing();
    var reachable = new Platform(9, 0, 330, 500, 355, 330, 355);
    var high = reachable with { Id = 5, Top = 240 };
    var distant = reachable with { Id = 6, Left = 800, Right = 950 };
    var plan = JumpPlanner.Find(pet, [Floor(), high, distant, reachable], new(), 1100);
    Assert(plan?.Platform == reachable && plan.Value.VelocityX > 0);
});
Test("Autonomous approach attaches and climbs with gravity suspended", () =>
{
    var sim = CreateSimulation(21);
    var pet = sim.Characters[0];
    var edge = new WindowEdge(5, true, 150, 200, 380, 200);
    var top = new Platform(5, 0, 150, 450, 200, 150, 200);
    pet.X = 138; pet.Y = 300; pet.Vx = 110; pet.Vy = 50;
    sim.Advance(FixedStepClock.Step, [top], new PetSettings(), [edge]);
    Assert(pet.State == PetState.ClimbUp && pet.Attachment is not null);
    Near(pet.Vy, 0);
    var y = pet.Y;
    sim.Advance(FixedStepClock.Step, [top], new PetSettings(), [edge]);
    Assert(pet.Y < y && pet.Vy == 0);
});
Test("Covering the top cancels a corner hang before pull-up", () =>
{
    var pet = new Character("Usagi", 1) { X = 97, Y = 255 };
    var edge = new WindowEdge(5, true, 100, 200, 450, 200);
    var top = new Platform(5, 0, 100, 350, 200, 100, 200);
    Assert(ClimbingSystem.Attach(pet, edge));
    Assert(ClimbingSystem.Step(pet, [edge], [top], FixedStepClock.Step) && pet.State == PetState.HangOnLedge);
    Assert(!ClimbingSystem.Step(pet, [edge], [], FixedStepClock.Step) && pet.Attachment is null && pet.State == PetState.DropDown);
});
Test("Intentional edge hop keeps DropDown and lands on lower support", () =>
{
    var top = new Platform(5, 0, 100, 350, 200, 100, 200);
    var floor = Floor(380);
    var platforms = new[] { top, floor };
    var sim = CreateSimulation(21);
    var pet = sim.Characters[0];
    pet.X = 325; pet.Y = 200; pet.Vx = 100; pet.Support = top; pet.Grounded = true;
    var settings = new PetSettings { EnableInteractions = false }; pet.Movement.DropDownChance = 1;
    sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.State == PetState.DropDown && pet.AnimationId == "WindowDrop" && pet.Vy < 0 && pet.Support is null);
    for (var i = 0; i < 90 && !pet.Grounded; i++) sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.Support == floor && pet.X > top.Right);
    Near(pet.Y, floor.Top);
});
Test("A disappeared platform cannot launch an intentional hop", () =>
{
    var sim = CreateSimulation(21);
    var pet = sim.Characters[0];
    pet.X = 325; pet.Y = 200; pet.Vx = 100; pet.Grounded = true;
    pet.Support = new Platform(5, 0, 100, 350, 200, 100, 200);
    var settings = new PetSettings(); pet.Movement.DropDownChance = 1; pet.Movement.JumpChance = 1;
    sim.Advance(FixedStepClock.Step, [Floor(380)], settings);
    Assert(pet.State == PetState.Fall && pet.Vy > 0 && pet.Support is null);
});
Test("Grabbing a climber detaches it and release selects the nearest platform", () =>
{
    var pet = new Character("Usagi", 1) { X = 97, Y = 255 };
    Assert(ClimbingSystem.Attach(pet, new WindowEdge(5, true, 100, 200, 450, 200)));
    pet.BeginDrag(); Assert(pet.IsGrabbed && pet.Attachment is null);
    var near = new Platform(6, 0, 100, 250, 248, 100, 248);
    pet.X = 150; pet.Y = 249;
    PhysicsEngine.Release(pet, [near, near with { Top = 252, Id = 7 }]);
    Assert(pet.State == PetState.Land && pet.Support == near);
    Near(pet.Y, 248);
});
Test("JSON characters have independent movement, physics, and custom states", () =>
{
    var definition = System.Text.Json.JsonSerializer.Deserialize("""
        {"id":"guest","name":"Guest","movement":{"walkSpeed":65,"jumpStrength":300,"restStates":[{"id":"Reading","weight":1}]},
         "physics":{"gravityScale":0.5,"canClimb":false},"behavior":{"activity":0.2,"curiosity":0,"social":0}}
        """, SettingsJsonContext.Default.CharacterDefinition)!;
    definition.Validate();
    Assert(definition.Id == "guest" && !definition.Physics.CanClimb);
    Near(definition.Movement!.JumpImpulse, 300);
    var guest = new Character(definition.Id, definition.Name, 4)
    { Physics = definition.Physics, Behavior = definition.Behavior, Movement = definition.Movement };
    var stock = new Character("Walker", 4);
    PhysicsEngine.Step(guest, [], 1000, .02);
    PhysicsEngine.Step(stock, [], 1000, .02);
    Near(guest.Vy, 10); Near(stock.Vy, 20);
    PhysicsEngine.Land(guest, Floor()); guest.X = 100; guest.DecisionTime = 0; guest.JumpCooldown = 3;
    guest.SetState(PetState.Idle);
    BehaviorEngine.Step(guest, null, [Floor()], new(), .02);
    Assert(guest.AnimationId == "Reading");
});
Test("Pack interaction rules belong to their stable character ID", () =>
{
    var guest = new Character("guest", "Friendly Rabbit", 1) { Y = 400, X = 200, Grounded = true };
    var partner = new Character("partner", "Guest", 2) { Y = 400, X = 210, Grounded = true };
    var definition = new CharacterDefinition { Id = "guest", Name = "Friendly Rabbit", Interactions =
        [new() { Id = "wave", Animation = "Wave", PartnerAnimation = "Smile", Trigger = "proximity", Probability = 1 }] };
    var registry = new InteractionRegistry(); registry.Update([], [definition]);
    var engine = new InteractionSystem();
    engine.Step([partner, guest], registry.Rules, .01, true);
    Assert(guest.AnimationId == "Wave" && partner.AnimationId == "Smile");
    Assert(ReferenceEquals(guest.Interaction, partner.Interaction));
    var shy = new Character("quiet", 3) { X = 210, Y = 400, Grounded = true, Behavior = new() { Social = 0 } };
    guest.ClearInteraction();
    new InteractionSystem().Step([guest, shy], registry.Rules, .01, true);
    Assert(guest.Interaction is null && shy.Interaction is null);
});
Test("Visibility settings preserve legacy flags and bound active characters", () =>
{
    var settings = new PetSettings { MaxActiveCharacters = 150, CharacterEnabled = new() { ["USAGI"] = false, ["guest"] = false, ["../invalid"] = true } };
    settings.Validate();
    Assert(settings.MaxActiveCharacters == 64 && !settings.ShowUsagi && settings.ShowMomonga && !settings.CharacterEnabled["GUEST"]);
    Assert(!settings.CharacterEnabled.ContainsKey("../invalid"));
    settings.MaxActiveCharacters = -3; settings.Validate(); Assert(settings.MaxActiveCharacters == 0);
});
static Character FleePet(int seed = 4, double x = 300, Platform? support = null)
{
    var platform = support ?? Floor();
    return new("cursor-test", "Cursor Test", seed)
    {
        X = x, Y = platform.Top, Grounded = true, Support = platform,
        MouseAvoidance = new() { BaseFleeProbability = 1, ReactionSeconds = 0, FleeDurationMin = 1, FleeDurationMax = 1 }
    };
}

Test("Cursor avoidance needs radius, motion, and an inward direction", () =>
{
    var pet = FleePet();
    Assert(!FleeFromCursor.Observe(pet, new(90, 350, 140, 350, .15, 1)));
    Assert(!FleeFromCursor.Observe(pet, new(200, 350, 200, 350, .15, 1.2)));
    Assert(!FleeFromCursor.Observe(pet, new(210, 350, 190, 350, .15, 1.4)));
    Assert(!FleeFromCursor.Observe(pet, new(200, 310, 200, 390, .15, 1.6)));
    Assert(FleeFromCursor.Observe(pet, new(155, 350, 210, 350, .15, 1.8)));
});
Test("Approach gets one roll and the faster approach raises the probability", () =>
{
    var pet = FleePet(); pet.MouseAvoidance.BaseFleeProbability = 0;
    Assert(!FleeFromCursor.Observe(pet, new(160, 350, 210, 350, .15, 1)));
    pet.MouseAvoidance.BaseFleeProbability = 1;
    Assert(!FleeFromCursor.Observe(pet, new(210, 350, 255, 350, .15, 1.2)));
    Assert(!FleeFromCursor.Observe(pet, new(255, 350, 190, 350, .15, 1.4)));
    Assert(FleeFromCursor.Observe(pet, new(190, 350, 245, 350, .15, 1.6)));
    var slow = 0; var fast = 0;
    for (var i = 0; i < 64; i++)
    {
        var calm = FleePet(i); var startled = FleePet(i);
        calm.MouseAvoidance.BaseFleeProbability = startled.MouseAvoidance.BaseFleeProbability = .3;
        if (FleeFromCursor.Observe(calm, new(160, 350, 175, 350, .15, 1))) slow++;
        if (FleeFromCursor.Observe(startled, new(5, 350, 215, 350, .15, 1))) fast++;
    }
    Assert(slow > 0 && fast > slow && fast < 64);
    var unboosted = 0;
    for (var i = 0; i < 64; i++)
    {
        var calm = FleePet(i); calm.MouseAvoidance.BaseFleeProbability = .3; calm.MouseAvoidance.ReactToFastCursor = false;
        if (FleeFromCursor.Observe(calm, new(5, 350, 215, 350, .15, 1))) unboosted++;
    }
    Assert(unboosted == slow);
});
Test("Flee reacts, runs away on either side, and expires", () =>
{
    foreach (var direction in new[] { -1, 1 })
    {
        var pet = FleePet(); pet.MouseAvoidance.ReactionSeconds = .08;
        Assert(FleeFromCursor.Observe(pet, new(300 - 150 * direction, 350, 300 - 80 * direction, 350, .15, 1)));
        Assert(pet.AnimationId == "Scared" && pet.Vx == 0);
        var sim = new Simulation(); sim.Characters.Add(pet);
        var floors = new[] { Floor() }; var settings = new PetSettings { EnableInteractions = false };
        for (var i = 0; i < 8; i++) sim.Advance(FixedStepClock.Step, floors, settings);
        Assert(pet.State == PetState.Run && pet.FacingLeft == (direction < 0) && Math.Sign(pet.Vx) == direction);
        for (var i = 0; i < 65; i++) sim.Advance(FixedStepClock.Step, floors, settings);
        Assert(!pet.IsFleeing);
    }
});
Test("Cooldown survives grab and requires a renewed approach", () =>
{
    var pet = FleePet();
    Assert(FleeFromCursor.Observe(pet, new(170, 350, 215, 350, .15, 1)));
    pet.BeginDrag(); Assert(!pet.IsFleeing); PhysicsEngine.Release(pet, [Floor()]);
    pet.SetState(PetState.Idle);
    Assert(!FleeFromCursor.Observe(pet, new(215, 350, 130, 350, .15, 2)));
    Assert(!FleeFromCursor.Observe(pet, new(130, 350, 215, 350, .15, 3)));
    Assert(!FleeFromCursor.Observe(pet, new(215, 350, 260, 350, .15, 14)));
    Assert(!FleeFromCursor.Observe(pet, new(260, 350, 130, 350, .15, 15)));
    Assert(FleeFromCursor.Observe(pet, new(130, 350, 215, 350, .15, 16)));
});
Test("Grab, petting, protected clips, and sleep keep priority", () =>
{
    var approach = new CursorMotion(150, 350, 215, 350, .15, 1);
    var grabbed = FleePet(); grabbed.BeginDrag();
    var petting = FleePet(); petting.SetState(PetState.Idle, "Petting");
    var interaction = FleePet(); interaction.Interaction = new(0, 4, 1, true, false);
    var protectedClip = FleePet(); protectedClip.ProtectedAnimationId = protectedClip.AnimationId;
    var asleep = FleePet(); asleep.SetState(PetState.Sleep);
    var waking = FleePet(); waking.SetState(PetState.Sleep); waking.MouseAvoidance.WakeFromSleep = true;
    foreach (var pet in new[] { grabbed, petting, interaction, protectedClip, asleep })
        Assert(!FleeFromCursor.Observe(pet, approach));
    Assert(FleeFromCursor.Observe(waking, approach));
    waking.PointerTrigger = "mouse";
    var sim = new Simulation(); sim.Characters.Add(waking);
    sim.Advance(FixedStepClock.Step, [Floor()], new());
    Assert(!waking.IsFleeing && waking.Interaction is not null && waking.AnimationId == "React");
});
Test("Flee stays on a narrow platform and respects a blocking window", () =>
{
    var top = new Platform(11, 0, 260, 360, 400, 260, 400);
    var pet = FleePet(x: 350, support: top);
    var sim = new Simulation(); sim.Characters.Add(pet);
    var platforms = new[] { top };
    var settings = new PetSettings { EnableInteractions = false };
    var motion = new CursorMotion(170, 350, 270, 350, .15, 1);
    sim.Advance(FixedStepClock.Step, platforms, settings, cursor: motion);
    for (var i = 0; i < 35; i++)
    {
        sim.Advance(FixedStepClock.Step, platforms, settings);
        Assert(pet.Grounded && pet.X >= 267 && pet.X <= 353);
    }
    var blocked = FleePet(x: 285);
    var world = new EscapeGeometry([new(320, 300, 390, 410)], []);
    sim.Characters.Clear(); sim.Characters.Add(blocked);
    var floor = new[] { Floor() };
    sim.Advance(FixedStepClock.Step, floor, settings, cursor: new(145, 350, 205, 350, .15, 1), geometry: world);
    for (var i = 0; i < 25; i++)
    {
        sim.Advance(FixedStepClock.Step, floor, settings, geometry: world);
        Assert(blocked.X <= 300.01 && blocked.Grounded);
    }
});
Test("Escape jumps land only on a reachable platform along a clear route", () =>
{
    var start = new Platform(1, 0, 100, 350, 400, 100, 400);
    var target = new Platform(2, 0, 370, 500, 390, 370, 390);
    var platforms = new[] { start, target };
    var sim = new Simulation(); var pet = FleePet(x: 340, support: start);
    sim.Characters.Add(pet);
    var settings = new PetSettings { EnableInteractions = false };
    var motion = new CursorMotion(195, 350, 270, 350, .15, 1);
    var clear = new EscapeGeometry([new(100, 400, 350, 550), new(370, 390, 500, 550)], [new(0, 0, 800, 700)]);
    sim.Advance(FixedStepClock.Step, platforms, settings, cursor: motion, geometry: clear);
    Assert(pet.State == PetState.Jump);
    for (var i = 0; i < 85 && !pet.Grounded; i++) sim.Advance(FixedStepClock.Step, platforms, settings, geometry: clear);
    Assert(pet.Support == target);
    var obstacle = new EscapeGeometry([new WorldRect(363, 180, 390, 510)], clear.Screens);
    var blocked = FleePet(x: 340, support: start); sim.Characters.Clear(); sim.Characters.Add(blocked);
    sim.Advance(FixedStepClock.Step, platforms, settings, cursor: motion, geometry: obstacle);
    Assert(blocked.Grounded && blocked.State != PetState.Jump);
});
Test("Shake detector counts fast strokes on either axis and fires once per grab", () =>
{
    var detector = new ShakeDetector(); var settings = new ShakeReactionSettings();
    foreach (var horizontal in new[] { true, false })
    {
        detector.Reset(0, 0, 0);
        for (var i = 1; i <= 8; i++)
        {
            var position = i % 2 == 1 ? 55 : 0;
            var detected = detector.Observe(horizontal ? position : 0, horizontal ? 0 : position, i * .1, settings);
            Assert(detected == (i == 6), $"Unexpected shake result at sample {i}");
        }
    }
});
Test("Ordinary drags, a single swipe, and slow strokes are ignored", () =>
{
    var detector = new ShakeDetector(); var settings = new ShakeReactionSettings();
    detector.Reset(0, 0, 0);
    Assert(!detector.Observe(350, 200, .05, settings));
    for (var i = 1; i <= 30; i++) Assert(!detector.Observe(350 + i * 30, 200 + i * 17, .05 + i * .03, settings));
    detector.Reset(0, 0, 0);
    for (var i = 1; i <= 12; i++) Assert(!detector.Observe(i % 2 == 1 ? 45 : 0, 0, i * .24, settings));
});
Test("Shake animation starts on rapid reversals and expires while the dizzy trigger stays latched", () =>
{
    var detector = new ShakeDetector(); var settings = new ShakeReactionSettings();
    detector.Reset(0, 0, 0);
    for (var i = 1; i <= 10; i++)
    {
        var time = i * .1;
        Assert(detector.Observe(i % 2 == 1 ? 55 : 0, 0, time, settings) == (i == 6));
        Assert(detector.IsShaking(time) == (i >= 3));
    }
    Assert(!detector.IsShaking(1.36));
    Assert(!detector.Observe(0, 0, 3, settings));
    for (var i = 1; i <= 7; i++)
        Assert(!detector.Observe(i % 2 == 1 ? 55 : 0, 0, 3 + i * .1, settings));
    Assert(detector.IsShaking(3.7));
    detector.Reset(0, 0, 4);
    Assert(!detector.IsShaking(4));
});
Test("Jitter and direction changes outside the rolling window are ignored", () =>
{
    var detector = new ShakeDetector(); var settings = new ShakeReactionSettings();
    detector.Reset(0, 0, 0);
    for (var i = 1; i <= 110; i++) Assert(!detector.Observe(i % 2 == 1 ? 12 : -12, i % 3, i * .02, settings));
    detector.Reset(0, 0, 0);
    for (var i = 1; i <= 18; i++) Assert(!detector.Observe(i % 2 == 1 ? 160 : 0, 0, i * .4, settings));
});
Test("Shaken release falls normally and starts Dizzy only after landing", () =>
{
    var pet = new Character("Shake test", 1) { X = 100, Y = 150 };
    var floor = Floor();
    pet.BeginDrag(); DizzyReaction.MarkShaken(pet, 1);
    Assert(pet.State == PetState.Grabbed && !pet.HasDizzyReaction);
    PhysicsEngine.Release(pet, [floor], 1.1);
    Assert(pet.State == PetState.Fall && !pet.Grounded && pet.HasDizzyReaction);
    var sim = new Simulation(); sim.Characters.Add(pet); var platforms = new[] { floor }; var settings = new PetSettings();
    for (var i = 0; i < 100 && !pet.Grounded; i++)
    {
        Assert(pet.State == PetState.Fall);
        sim.Advance(FixedStepClock.Step, platforms, settings);
    }
    Assert(pet.State == PetState.Dizzy && pet.Support == floor);
    Near(pet.Y, floor.Top); Near(pet.Vy, 0); Near(pet.Vx, 0);
});
Test("Dizzy follows moving support, plays recovery, then returns to Idle", () =>
{
    var top = new Platform(5, 0, 70, 450, 250, 70, 250);
    var pet = new Character("Shake test", 1) { X = 125, Y = 250 };
    pet.ShakeReaction.DizzyDurationSeconds = 2;
    pet.BeginDrag(); DizzyReaction.MarkShaken(pet, 1); PhysicsEngine.Release(pet, [top], 1.1);
    Assert(pet.State == PetState.Dizzy);
    var shifted = top with { Left = 110, Right = 490, Top = 265, OriginX = 110, OriginY = 265 };
    var sim = new Simulation(); sim.Characters.Add(pet); var platforms = new[] { shifted }; var settings = new PetSettings();
    for (var i = 0; i < 119; i++) sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.State == PetState.Dizzy && pet.Support == shifted); Near(pet.X, 165); Near(pet.Y, 265);
    sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.State == PetState.DizzyRecovery && pet.AnimationId == "dizzy_recovery");
    for (var i = 0; i < 24; i++) sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.State == PetState.Idle && !pet.HasDizzyReaction && pet.Support == shifted); Near(pet.X, 165);
});
Test("Dizzy suppresses flee, interaction, climbing and jumping but allows re-grab", () =>
{
    var top = new Platform(5, 0, 70, 450, 250, 70, 250);
    var pet = FleePet(x: 125, support: top);
    pet.ShakeReaction.RecoverySeconds = 0;
    pet.BeginDrag(); DizzyReaction.MarkShaken(pet, 1); PhysicsEngine.Release(pet, [top], 1.1);
    Assert(!FleeFromCursor.Observe(pet, new(-25, 200, 45, 200, .15, 2)));
    Assert(!ClimbingSystem.Attach(pet, new(5, true, 70, 250, 550, 250)));
    PhysicsEngine.Jump(pet, 400);
    var other = Standing("Friend"); other.X = 130; other.Y = 250;
    new InteractionSystem().Step([pet, other], [new() { Probability = 1 }], .01, true);
    Assert(pet.Grounded && pet.State == PetState.Dizzy && pet.Interaction is null);
    pet.BeginDrag();
    Assert(pet.State == PetState.Grabbed && !DizzyReaction.CanTrackGrab(pet, 2));
    PhysicsEngine.Release(pet, [top], 2.1);
    Assert(pet.State == PetState.Dizzy);
    var sim = new Simulation(); sim.Characters.Add(pet); var platforms = new[] { top }; var settings = new PetSettings();
    for (var i = 0; i < 180; i++) sim.Advance(FixedStepClock.Step, platforms, settings);
    Assert(pet.State == PetState.Idle && !pet.HasDizzyReaction);
    pet.BeginDrag();
    Assert(!DizzyReaction.CanTrackGrab(pet, 5) && DizzyReaction.CanTrackGrab(pet, 6.2));
    PhysicsEngine.Release(pet, [top], 6.25);
    Assert(pet.State == PetState.Land && !pet.HasDizzyReaction);
});
Test("Cancelled mouse capture does not queue a newly detected shake", () =>
{
    var pet = Standing();
    pet.BeginDrag(); DizzyReaction.MarkShaken(pet, 1);
    PhysicsEngine.Release(pet, [Floor()]);
    Assert(pet.State == PetState.Land && !pet.HasDizzyReaction);
    pet.BeginDrag();
    PhysicsEngine.Release(pet, [Floor()], 2);
    Assert(pet.State == PetState.Land && !pet.HasDizzyReaction);
});
Test("Dizzy can fall when its support disappears and resume after landing", () =>
{
    var top = new Platform(5, 0, 70, 450, 250, 70, 250);
    var floor = Floor();
    var pet = new Character("Shake test", 1) { X = 125, Y = 250 };
    pet.BeginDrag(); DizzyReaction.MarkShaken(pet, 1); PhysicsEngine.Release(pet, [top], 1.1);
    var sim = new Simulation(); sim.Characters.Add(pet); var floors = new[] { floor }; var settings = new PetSettings();
    sim.Advance(FixedStepClock.Step, floors, settings);
    Assert(pet.State == PetState.Fall && !pet.Grounded && pet.HasDizzyReaction);
    for (int i = 0; i < 55 && !pet.Grounded; i++) sim.Advance(FixedStepClock.Step, floors, settings);
    Assert(pet.State == PetState.Dizzy && pet.Support == floor); Near(pet.X, 125);
});
Test("Optional dizzy clips fall back, with loop and one-shot playback", () =>
{
    var manifest = new AnimationManifest();
    manifest.Animations["Sit"] = new() { FrameCount = 6, Loop = false };
    manifest.Animations["React"] = new() { FrameCount = 4, Loop = true };
    Assert(manifest.Resolve("dizzy") == "Sit" && manifest.Resolve("dizzy_recovery") == "React");
    var player = new AnimationPlayer();
    player.Update("dizzy", manifest.Animations["Sit"], 0, forceLoop: true);
    for (int i = 0; i < 3; i++) player.Update("dizzy", manifest.Animations["Sit"], .21, forceLoop: true);
    Assert(player.Frame == 0 && !player.Finished);
    player.Update("dizzy_recovery", manifest.Animations["React"], 0, forceOnce: true);
    for (int i = 0; i < 3; i++) player.Update("dizzy_recovery", manifest.Animations["React"], .21, forceOnce: true);
    Assert(player.Frame == 3 && player.Finished);
});
var leftWall = new WindowEdge(91, true, 360, 180, 460, 180);
var wallOnly = new[] { leftWall };
var wallFloor = new[] { Floor() };
var wallSettings = new PetSettings { EnableInteractions = false };
const double step = FixedStepClock.Step;

Character GroundedApproach(double speed, double distance = 1)
{
    var pet = Standing();
    pet.X = leftWall.X - .23 * pet.Width - distance;
    pet.Vx = speed;
    pet.DecisionTime = 10;
    pet.SetState(speed < 135 ? PetState.Walk : PetState.Run);
    return pet;
}

Test("Gentle wall contact stops, and disabled reactions still block the wall", () =>
{
    var walker = GroundedApproach(110);
    PhysicsEngine.Step(walker, wallFloor, 1100, step, wallOnly);
    Near(walker.X, leftWall.X - .23 * walker.Width);
    Assert(walker.State == PetState.Idle && walker.Grounded && walker.Vx == 0 && walker.LastWallImpactSpeed == 0);
    var runner = GroundedApproach(500);
    runner.WallCollision.Enabled = false;
    PhysicsEngine.Step(runner, wallFloor, 1100, step, wallOnly);
    Assert(runner.State == PetState.Idle && runner.Vx == 0);
    Near(runner.X, walker.X);
});

Test("Fast running takes precedence over automatic climbing and recoils into Idle", () =>
{
    var pet = GroundedApproach(160);
    var sim = new Simulation();
    sim.Characters.Add(pet);
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    var contact = leftWall.X - .23 * pet.Width;
    Near(pet.X, contact); Near(pet.LastWallImpactSpeed, 160); Near(pet.Vx, -32); Near(pet.Vy, 0);
    Assert(pet.State == PetState.WallBonk && pet.AnimationId == "wall_bonk" && pet.Attachment is null && !pet.FacingLeft);
    PhysicsEngine.Jump(pet, 500);
    Assert(pet.Grounded && !ClimbingSystem.Attach(pet, leftWall));
    for (var i = 0; i < 33; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Idle && pet.Grounded && pet.X < contact && pet.X > contact - 8 && pet.Vx == 0);
});

Test("Jump wall impact measures horizontal speed, keeps gravity, and settles after landing", () =>
{
    var pet = GroundedApproach(160);
    pet.Y = 310;
    pet.Support = Floor(310);
    PhysicsEngine.Jump(pet, 420);
    var sim = new Simulation(); sim.Characters.Add(pet);
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.WallBonk && !pet.Grounded); Near(pet.Vy, -420 + 1100 * step);
    Near(pet.LastWallImpactSpeed, 160);
    for (var i = 0; i < 33; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Fall && pet.Vy > 0 && !pet.HasDizzyReaction);
    for (var i = 0; i < 60 && pet.State != PetState.Land; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Land && pet.Grounded);
    for (var i = 0; i < 15; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Idle);
    var mostlyVertical = new Character("mostly vertical", 1) { X = 339.6, Y = 250, Vx = 40, Vy = 800 };
    PhysicsEngine.Step(mostlyVertical, wallFloor, 1100, step, wallOnly);
    Assert(mostlyVertical.State == PetState.Fall && mostlyVertical.Vx == 0 && mostlyVertical.LastWallImpactSpeed == 0);
});

Test("Swept wall collision selects the nearest exposed side and lets pets move above it", () =>
{
    var farther = leftWall with { X = 400, WindowId = 92 };
    var fast = GroundedApproach(2000, 30);
    PhysicsEngine.Step(fast, wallFloor, 1100, .05, [farther, leftWall]);
    Near(fast.X, leftWall.X - fast.Width * .23); Near(fast.Vx, -120); Near(fast.LastWallImpactSpeed, 2000);
    var above = new Character("over the top", 1) { X = 320, Y = 160, Vx = 1400 };
    PhysicsEngine.Step(above, wallFloor, 1100, .05, wallOnly);
    Assert(above.X > leftWall.X && above.LastWallImpactSpeed == 0);
    var corner = new Character("grazes the upper corner", 1) { X = 320, Y = 160, Vx = 1000, Vy = 600 };
    PhysicsEngine.Step(corner, wallFloor, 1100, .05, wallOnly);
    Assert(corner.State == PetState.WallBonk && corner.X < leftWall.X);
    var top = new Platform(91, 0, 360, 600, 180, 360, 180);
    var landsOnTop = new Character("clears the corner", 1) { X = 320, Y = 160, Vx = 1600, Vy = 600 };
    PhysicsEngine.Step(landsOnTop, [top], 1100, .05, wallOnly);
    Assert(landsOnTop.State == PetState.Land && landsOnTop.Support == top && landsOnTop.X > leftWall.X);
});

Test("Wall contact needs both cooldown and separation before another bonk", () =>
{
    var pet = GroundedApproach(170);
    pet.WallCollision.ReboundMultiplier = 0;
    pet.WallCollision.StunDurationSeconds = .10;
    pet.WallCollision.CooldownSeconds = .45;
    PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    for (var i = 0; i < 8; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    pet.Vx = -200;
    PhysicsEngine.Step(pet, wallFloor, 1100, .05, wallOnly);
    pet.Vx = 400;
    PhysicsEngine.Step(pet, wallFloor, 1100, .05, wallOnly);
    Assert(pet.State == PetState.Idle && pet.Vx == 0 && pet.LastWallImpactSpeed == 170);
    // Make another valid impact after the cooldown, and then stay against the wall through its next cooldown.
    pet.Vx = -200;
    PhysicsEngine.Step(pet, wallFloor, 1100, .05, wallOnly);
    pet.Vx = 0;
    for (var i = 0; i < 25; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    pet.Vx = 210;
    PhysicsEngine.Step(pet, wallFloor, 1100, .05, wallOnly);
    Assert(pet.State == PetState.WallBonk && pet.LastWallImpactSpeed == 210);
    for (var i = 0; i < 40; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    pet.Vx = 220;
    PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    Assert(pet.State == PetState.Idle && pet.Vx == 0 && pet.LastWallImpactSpeed == 210);
});

Test("Grab interrupts a strong bonk; explicit ledge attachment stays in control", () =>
{
    var pet = GroundedApproach(400);
    PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    Assert(pet.IsWallBonking);
    var x = pet.X;
    pet.BeginDrag();
    PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    Assert(pet.IsGrabbed && !pet.HasDizzyReaction); Near(pet.X, x);
    PhysicsEngine.Release(pet, wallFloor);
    for (var i = 0; i < 35; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
    Assert(pet.Grounded && !pet.HasDizzyReaction && !pet.IsWallBonking);
    var climber = GroundedApproach(400);
    climber.Y = leftWall.Top + 55;
    Assert(ClimbingSystem.Attach(climber, leftWall));
    ClimbingSystem.Step(climber, wallOnly, [new(91, 0, 360, 600, 180, 360, 180)], step);
    PhysicsEngine.Step(climber, wallFloor, 1100, step, wallOnly);
    Assert(climber.State == PetState.HangOnLedge && climber.Attachment is not null && climber.LastWallImpactSpeed == 0);
});

Test("Strong grounded and airborne bonks share Dizzy and return to Idle", () =>
{
    var grounded = GroundedApproach(300);
    var airborne = new Character("airborne", 2) { X = grounded.X, Y = 280, Vx = 300, Vy = -400 };
    airborne.SetState(PetState.Jump);
    grounded.ShakeReaction.Enabled = false;
    var sim = new Simulation(); sim.Characters.AddRange([grounded, airborne]);
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(grounded.IsWallBonking && airborne.IsWallBonking && !grounded.HasDizzyReaction && !airborne.HasDizzyReaction);
    for (var i = 0; i < 33; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(grounded.State == PetState.Dizzy && grounded.Grounded);
    Assert(airborne.State == PetState.Fall && airborne.HasDizzyReaction && !airborne.Grounded);
    var sawDizzy = false;
    var sawRecovery = false;
    for (var i = 0; i < 300 && airborne.HasDizzyReaction; i++)
    {
        sim.Advance(step, wallFloor, wallSettings, wallOnly);
        sawDizzy |= airborne.Grounded && airborne.State == PetState.Dizzy;
        sawRecovery |= airborne.State == PetState.DizzyRecovery;
    }
    Assert(sawDizzy && sawRecovery && airborne.Grounded && !airborne.HasDizzyReaction && airborne.State == PetState.Idle);
});

Test("Two characters resolve opposite wall faces independently with scaled thresholds", () =>
{
    var rightWall = leftWall with { LeftSide = false, X = 450 };
    var runner = GroundedApproach(160);
    var other = Standing("second"); other.Scale = 1.5; other.Width = 132; other.X = 482; other.Vx = -150;
    other.WallCollision.MinimumImpactSpeed = 85;
    other.WallCollision.StrongImpactSpeed = 95;
    other.WallCollision.StrongImpactTriggersDizzy = false;
    var sim = new Simulation(); sim.Characters.AddRange([runner, other]);
    other.DecisionTime = 10;
    sim.Advance(step, wallFloor, wallSettings, [leftWall, rightWall]);
    Assert(runner.IsWallBonking && runner.Vx < 0 && !runner.FacingLeft);
    Assert(other.IsWallBonking && other.Vx > 0 && other.FacingLeft);
    Near(other.X, rightWall.X + .23 * other.Width); Near(other.LastWallImpactSpeed, 150);
    for (var i = 0; i < 33; i++) sim.Advance(step, wallFloor, wallSettings, [leftWall, rightWall]);
    Assert(other.State == PetState.Idle && !other.HasDizzyReaction);
});

Test("Wall Bonk configuration deserializes, validates, and exposes an optional fallback clip", () =>
{
    var definition = System.Text.Json.JsonSerializer.Deserialize(
        """{"id":"wall-test","name":"Guest","wallCollision":{"minimumImpactSpeed":200,"strongImpactSpeed":20,"reboundMultiplier":2,"stunDurationSeconds":-10,"dizzyDurationSeconds":1.25}}""",
        SettingsJsonContext.Default.CharacterDefinition)!;
    definition.Validate();
    Near(definition.WallCollision.MinimumImpactSpeed, 200); Near(definition.WallCollision.StrongImpactSpeed, 200);
    Near(definition.WallCollision.ReboundMultiplier, .5); Near(definition.WallCollision.StunDurationSeconds, .1);
    Near(definition.WallCollision.DizzyDurationSeconds, 1.25);
    var settings = System.Text.Json.JsonSerializer.Deserialize("""{"wallCollision":{"Usagi":{"enabled":false}}}""", SettingsJsonContext.Default.PetSettings)!;
    settings.Validate();
    Assert(settings.WallCollision.TryGetValue("usagi", out var config) && !config.Enabled);
    var manifest = new AnimationManifest(); manifest.Animations["React"] = new();
    Assert(manifest.Resolve("wall_bonk") == "React");
});

Test("Real impacts alternate between bonk and tumble while preserving strong-hit dizziness", () =>
{
    var pet = GroundedApproach(160);
    pet.HasWallTumbleAnimation = true;
    var approachX = pet.X;
    var sim = new Simulation(); sim.Characters.Add(pet);
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.IsWallBonking && pet.AnimationId == "wall_bonk");
    for (var i = 0; i < 33; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Idle);
    pet.Vx = 400;
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(!pet.IsWallBonking && pet.LastWallImpactSpeed == 160);
    pet.X -= 30;
    pet.Vx = 0;
    pet.DecisionTime = 10;
    for (var i = 0; i < 60; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    pet.X = approachX;
    pet.Y = 307;
    pet.Vx = 300;
    pet.Grounded = false;
    pet.Support = null;
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.IsWallBonking && pet.AnimationId == "wall_tumble"); Near(pet.WallBonkTime, 0);
    for (var i = 0; i < 32; i++) sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.AnimationId == "wall_tumble" && pet.Grounded && !pet.HasDizzyReaction);
    sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Assert(pet.State == PetState.Dizzy && pet.HasDizzyReaction && pet.Support == wallFloor[0]);
});

Test("Usagi-style wall reactions show Dizzy after bonk and get up only after landing from tumble", () =>
{
    var pet = GroundedApproach(160);
    pet.HasWallTumbleAnimation = true;
    pet.WallGetUpDuration = .5;
    pet.WallCollision.DizzyAfterBonk = true;
    pet.WallCollision.DizzyDurationSeconds = 1.25;
    pet.WallCollision.TumbleEndHoldSeconds = .2;
    var approachX = pet.X;
    var sim = new Simulation(); sim.Characters.Add(pet);
    void Tick() => sim.Advance(step, wallFloor, wallSettings, wallOnly);
    Tick();
    for (var i = 0; i < 32; i++) Tick();
    Assert(pet.AnimationId == "wall_bonk" && !pet.HasDizzyReaction);
    Tick();
    Assert(pet.State == PetState.Dizzy && pet.Grounded);
    pet.X -= 30;
    for (var i = 0; i < 74; i++) Tick();
    Assert(pet.State == PetState.Dizzy);
    Tick();
    Assert(pet.State == PetState.DizzyRecovery);
    for (var i = 0; i < 300 && pet.HasDizzyReaction; i++) Tick();
    Assert(pet.State == PetState.Idle);

    pet.X = approachX;
    pet.Y = 220;
    pet.Vx = 160;
    pet.Vy = -210;
    pet.Grounded = false;
    pet.Support = null;
    Tick();
    Assert(pet.AnimationId == "wall_tumble" && !pet.Grounded);
    for (var i = 0; i < 44; i++) Tick();
    Assert(pet.AnimationId == "wall_tumble"); Near(pet.WallBonkTime, 44 * step);
    Tick();
    Assert(pet.State == PetState.Fall && !pet.Grounded && !pet.HasDizzyReaction);
    for (var i = 0; i < 120 && !pet.Grounded; i++) Tick();
    Assert(pet.AnimationId == "wall_get_up" && pet.Support == wallFloor[0]);
    for (var i = 0; i < 29; i++) Tick();
    Assert(pet.AnimationId == "wall_get_up" && pet.Grounded && pet.Vx == 0);
    Tick();
    Assert(pet.State == PetState.Idle && !pet.HasDizzyReaction);
});

Test("Optional wall fall follows the impact once, keeps gravity and allows landing during playback", () =>
{
    foreach (var airborne in new[] { false, true })
    {
        var pet = GroundedApproach(160);
        pet.WallFallDuration = .4;
        if (airborne) { pet.Y = 220; pet.Grounded = false; pet.Support = null; pet.Vy = 50; }
        var simulation = new Simulation(); simulation.Characters.Add(pet);
        void Tick() => simulation.Advance(step, wallFloor, wallSettings, wallOnly);
        Tick();
        Assert(pet.AnimationId == "wall_bonk", "Impact phase did not start");
        for (var i = 0; i < 32; i++) Tick();
        Assert(pet.AnimationId == "wall_bonk", "Impact ended before its configured duration");
        var previousY = pet.Y;
        Tick();
        Assert(pet.AnimationId == "wall_fall" && pet.IsWallBonking && !pet.HasDizzyReaction, "Follow-up did not start after impact");
        Near(pet.WallBonkTime, 0);
        Tick();
        Assert(!airborne || pet.Grounded || pet.Y > previousY, "Airborne gravity did not continue");
        for (var i = 0; i < 22; i++) Tick();
        Assert(pet.AnimationId == "wall_fall" && pet.Grounded, $"Follow-up landing state: airborne={airborne}, state={pet.AnimationId}, y={pet.Y}, t={pet.WallBonkTime}");
        Tick();
        Assert(!pet.IsWallBonking && pet.Grounded && pet.State is PetState.Idle or PetState.Land, "Follow-up did not settle after landing");
    }
});

Test("Strong wall impact finishes the follow-up fall before queuing Dizzy for a safe landing", () =>
{
    var pet = GroundedApproach(300);
    pet.WallFallDuration = .4;
    pet.Y = 220; pet.Grounded = false; pet.Support = null;
    var platforms = new[] { Floor(2000) };
    var simulation = new Simulation(); simulation.Characters.Add(pet);
    void Tick() => simulation.Advance(step, platforms, wallSettings, wallOnly);
    Tick();
    for (var i = 0; i < 33; i++) Tick();
    Assert(pet.AnimationId == "wall_fall" && !pet.HasDizzyReaction && !pet.Grounded);
    for (var i = 0; i < 24; i++) Tick();
    Assert(pet.State == PetState.Fall && pet.HasDizzyReaction && !pet.Grounded && pet.Vy > 0);
    for (var i = 0; i < 240 && !pet.Grounded; i++) Tick();
    Assert(pet.State == PetState.Dizzy && pet.Grounded);
});

Test("Grab cancels a pending or playing wall fall without restarting the sequence on release", () =>
{
    foreach (var duringFollowUp in new[] { false, true })
    {
        var pet = GroundedApproach(160);
        pet.WallFallDuration = .4;
        PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
        if (duringFollowUp) for (var i = 0; i < 33; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
        Assert(pet.AnimationId == (duringFollowUp ? "wall_fall" : "wall_bonk"));
        pet.BeginDrag();
        var oldY = pet.Y;
        PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
        Assert(pet.IsGrabbed); Near(pet.Y, oldY);
        PhysicsEngine.Release(pet, wallFloor);
        for (var i = 0; i < 90; i++) PhysicsEngine.Step(pet, wallFloor, 1100, step, wallOnly);
        Assert(!pet.IsWallBonking && !pet.HasDizzyReaction && pet.Grounded);
    }
});

Test("Back landing waits for support and strong-impact Dizzy follows any get-up", () =>
{
    foreach (var earlyLanding in new[] { false, true })
    foreach (var hasGetUp in new[] { false, true })
    {
        var pet = GroundedApproach(300);
        pet.WallFallDuration = pet.WallBackLandDuration = .4;
        pet.WallGetUpDuration = hasGetUp ? .5 : 0;
        pet.Y = 220; pet.Grounded = false; pet.Support = null;
        var platforms = new[] { Floor(earlyLanding ? 400 : 2000) };
        var simulation = new Simulation(); simulation.Characters.Add(pet);
        void Tick() => simulation.Advance(step, platforms, wallSettings, wallOnly);
        Tick();
        for (var i = 0; i < 33; i++) Tick();
        Assert(pet.AnimationId == "wall_fall");
        for (var i = 0; i < 24; i++) Tick();
        Assert(!pet.HasDizzyReaction);
        if (!earlyLanding)
        {
            Assert(pet.AnimationId == "wall_fall" && !pet.Grounded);
            var oldY = pet.Y;
            Tick();
            Assert(pet.Y > oldY && pet.AnimationId == "wall_fall");
            for (var i = 0; i < 300 && !pet.Grounded; i++) Tick();
        }
        Assert(pet.Grounded && pet.AnimationId == "wall_back_land");
        Near(pet.Y, platforms[0].Top);
        Near(pet.WallBonkTime, 0);
        for (var i = 0; i < 23; i++) Tick();
        Assert(pet.AnimationId == "wall_back_land" && pet.Grounded && !pet.HasDizzyReaction);
        Tick();
        if (hasGetUp)
        {
            Assert(pet.AnimationId == "wall_get_up" && pet.Grounded && !pet.HasDizzyReaction);
            for (var i = 0; i < 29; i++) Tick();
            Assert(pet.AnimationId == "wall_get_up" && !pet.HasDizzyReaction);
            Tick();
        }
        Assert(pet.State == PetState.Dizzy && pet.HasDizzyReaction && pet.Grounded);
    }
});

Test("Back landing releases disappearing support and can be interrupted by a new grab", () =>
{
    var pet = GroundedApproach(160);
    pet.WallFallDuration = pet.WallBackLandDuration = .4;
    var simulation = new Simulation(); simulation.Characters.Add(pet);
    void Tick(IReadOnlyList<Platform> platforms) => simulation.Advance(step, platforms, wallSettings, wallOnly);
    Tick(wallFloor);
    for (var i = 0; i < 57; i++) Tick(wallFloor);
    Assert(pet.AnimationId == "wall_back_land" && pet.Grounded);
    var oldY = pet.Y;
    Tick(Array.Empty<Platform>());
    Assert(pet.AnimationId == "wall_fall" && !pet.Grounded && pet.Y > oldY);
    var lower = new[] { Floor(oldY + 35) };
    for (var i = 0; i < 120 && !pet.Grounded; i++) Tick(lower);
    Assert(pet.AnimationId == "wall_back_land" && pet.Grounded);
    pet.BeginDrag();
    Assert(pet.IsGrabbed);
    PhysicsEngine.Release(pet, lower);
    for (var i = 0; i < 90; i++) PhysicsEngine.Step(pet, lower, 1100, step, wallOnly);
    Assert(pet.Grounded && !pet.IsWallBonking && !pet.HasDizzyReaction);
});

Console.WriteLine($"\n{passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

