using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AirportFlow;
using static AirportFlow.AirportModel;

static void Check(bool condition, string why)
{
    if (!condition) throw new InvalidOperationException(why);
}

static void Advance(AirportModel model, float seconds, Action dispatch = null)
{
    int ticks = (int)Math.Round(seconds / Step);
    for (int i = 0; i < ticks; i++)
    {
        dispatch?.Invoke();
        model.Tick();
        Check(IsValidSave(model.Data), "Invariant violated at " + model.Data.time);
    }
}

static void Dispatch(AirportModel model)
{
    foreach (var flight in model.Data.flights)
    {
        if (flight.state == FlightState.Ready) model.Depart(flight.id);
        if (flight.state != FlightState.Holding) continue;
        foreach (var gate in model.Data.gates)
            if (model.Assign(flight.id, gate.id)) break;
    }
    if (model.Data.reward) model.ClaimReward(model.RewardChoices()[0]);
}

var contentJson = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "airport-content-v1.json"));
var contentOptions = new JsonSerializerOptions { IncludeFields = true };
var liveContent = JsonSerializer.Deserialize<AirportLiveContent>(contentJson, contentOptions);
Check(liveContent.IsValid(), "the published content channel must meet the runtime contract");
Check(liveContent.flightIntervals.SequenceEqual(AirportLiveContent.BuiltIn.flightIntervals) &&
    liveContent.mediumRates.SequenceEqual(AirportLiveContent.BuiltIn.mediumRates) &&
    liveContent.firstEventAt == AirportLiveContent.BuiltIn.firstEventAt &&
    liveContent.eventInterval == AirportLiveContent.BuiltIn.eventInterval,
    "initial downloaded content matches installed tuning");
liveContent.schema++;
Check(!liveContent.IsValid(), "a newer data schema must not activate");
liveContent.schema--;
liveContent.flightIntervals[0] = float.NaN;
Check(!liveContent.IsValid(), "non-finite numbers must be rejected");
liveContent.flightIntervals[0] = 5f;
Check(!liveContent.IsValid(), "excessive early demand must be rejected");
liveContent.flightIntervals[0] = 40f;
Check(liveContent.IsValid(), "healthy interval accepted");
var defaultTuning = new AirportModel(21);
var patchedTuning = new AirportModel(21) { LiveContent = liveContent };
Advance(defaultTuning, 1f);
Advance(patchedTuning, 1f);
defaultTuning.Data.nextSpawn = patchedTuning.Data.nextSpawn = 0;
defaultTuning.Tick();
patchedTuning.Tick();
Check(Math.Abs(patchedTuning.Data.nextSpawn - defaultTuning.Data.nextSpawn - 10f) < .001f,
    "downloaded interval must affect the next demand cycle without changing random order");
Console.WriteLine("PASS content channel schema, safe ranges, and model integration");

var relaxed = new AirportModel(28, AirportSite.Incheon, AirportDifficulty.Relaxed);
var standard = new AirportModel(28, AirportSite.Incheon);
var expert = new AirportModel(28, AirportSite.Incheon, AirportDifficulty.Expert);
Check(relaxed.Data.nextSpawn > standard.Data.nextSpawn && standard.Data.nextSpawn > expert.Data.nextSpawn &&
    relaxed.FindFlight(1).fuel > standard.FindFlight(1).fuel && standard.FindFlight(1).fuel > expert.FindFlight(1).fuel,
    "difficulty affects the opening schedule and holding margin");
foreach (var airport in new[] {relaxed, standard, expert})
{
    airport.Data.nextSpawn = 0;
    airport.Tick();
    Check(IsValidSave(airport.Data), "difficulty must produce a valid session");
}
Check(relaxed.Data.nextSpawn > standard.Data.nextSpawn && standard.Data.nextSpawn > expert.Data.nextSpawn,
    "difficulty affects regular traffic after the first spawn");
var encodedExpert = JsonSerializer.Serialize(expert.Data, contentOptions);
var restoredExpert = new AirportModel(JsonSerializer.Deserialize<AirportData>(encodedExpert, contentOptions));
Check(restoredExpert.Data.difficulty == AirportDifficulty.Expert && restoredExpert.Data.nextSpawn == expert.Data.nextSpawn,
    "resuming keeps the saved difficulty and schedule");
var legacy = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(standard.Data, contentOptions)).AsObject();
legacy.Remove("difficulty");
var legacyStandard = JsonSerializer.Deserialize<AirportData>(legacy.ToJsonString(), contentOptions);
Check(IsValidSave(legacyStandard) && legacyStandard.difficulty == AirportDifficulty.Standard,
    "old saves keep the original standard tuning");
legacyStandard.difficulty = (AirportDifficulty)99;
Check(!IsValidSave(legacyStandard), "invalid saved difficulties are rejected");
foreach (var airport in new[] {relaxed, standard, expert})
{
    airport.FindFlight(1).fuel = .001f;
    airport.Tick();
}
Check(relaxed.Data.rating > standard.Data.rating && standard.Data.rating > expert.Data.rating,
    "difficulty also changes the rating loss for a diversion");
Console.WriteLine("PASS difficulty tuning, saved selection, and legacy Standard restoration");

Check(AirportCampaign.IsUnlocked(0, 1) && !AirportCampaign.IsUnlocked(0, 2) &&
    !AirportCampaign.IsUnlocked(0, 5) && !AirportCampaign.IsUnlocked(10, 11), "a new airport starts at stage 1");
Check(AirportCampaign.ClearCount(0, 1) == 4 && AirportCampaign.ClearCount(5, 1) == 5 &&
    AirportCampaign.ClearCount(0, 2) == 7 && AirportCampaign.ClearCount(-1, 3) == 10,
    "previous difficulty clears migrate without overwriting newer progress");
Check(WorldAirports.Selectable.Select(AirportCampaign.ProgressKey).Distinct().Count() == WorldAirports.Selectable.Length,
    "each airport has a separate stage progress key");
foreach (var site in WorldAirports.Selectable)
for (int stage = 1; stage <= StageCount; stage++)
{
    var airport = StartCampaignStage(12, site, stage);
    int expectedGates = stage >= 7 ? 4 : stage >= 4 ? 3 : 2;
    Check(IsValidSave(airport.Data) && airport.Data.flightsHandled == 0 && airport.Data.score == 0 &&
        airport.CampaignGoal > 0 && airport.StageIndex == stage - 1 &&
        airport.Data.difficulty == AirportCampaign.Difficulty(stage), "stage opens at its tier with a fresh ledger: " + site + " " + stage);
    Check(airport.ConnectedStageGates() == expectedGates &&
        airport.Data.gates.Count(gate => gate.helipad) == (stage >= 8 ? 1 : 0) &&
        airport.TerminalCount == (stage >= 7 ? 3 : stage >= 4 ? 2 : 1) &&
        (stage >= 8 ? airport.AuxiliaryRunwayLinked : !airport.HasAuxiliaryRunway),
        "each stage starts with connected facilities: " + site + " " + stage);
    airport.Data.flightsHandled = airport.CampaignGoal - 1;
    Check(AirportCampaign.RecordClear(stage - 1, airport) == stage - 1, "one departure short cannot clear");
    airport.Data.flightsHandled++;
    Check(AirportCampaign.RecordClear(stage - 1, airport) == stage &&
        AirportCampaign.RecordClear(stage, airport) == stage &&
        (stage == 1 || AirportCampaign.RecordClear(stage - 2, airport) == stage - 2),
        "clear advances exactly one stage and replay or skips cannot advance it");
    airport.Data.rating = 0;
    Check(AirportCampaign.RecordClear(stage - 1, airport) == stage - 1, "a closed airport cannot clear");
}
Check(AirportCampaign.IsUnlocked(4, 5) && !AirportCampaign.IsUnlocked(4, 8) &&
    AirportCampaign.IsUnlocked(7, 8) && !AirportCampaign.IsUnlocked(0, 5), "difficulty opens after its previous stage group");
Check(AirportCampaign.RecordClear(1, StartMission(AirportMission.Fukuoka)) == 1, "missions do not advance stages");

foreach (int stage in new[] { 1, 4, 8, 10 })
{
    var airport = StartCampaignStage(19, AirportSite.Incheon, stage);
    if (stage > 1) airport.SetAutomation(true);
    for (int i = 0; i < 18000 && !airport.CampaignCleared && !airport.Ended; i++)
    {
        if (stage == 1) Dispatch(airport);
        else if (airport.Data.reward) airport.ClaimReward(airport.RewardChoices()[0]);
        airport.Tick();
        Check(IsValidSave(airport.Data), "active campaign reservations remain valid");
    }
    if (!airport.CampaignCleared)
        Console.WriteLine(string.Join(" | ", airport.Data.flights.Select(f => f.id + ":" + f.state + ":" + f.node + ">" + f.next + " g" + f.gate + " " + f.waiting)) +
            " deadlocks=" + airport.Deadlock.Count + " reason=" + airport.EndReason);
    Check(airport.CampaignCleared && airport.Data.flightsHandled == airport.CampaignGoal,
        "real arrivals complete the selected stage: " + stage + ", handled: " + airport.Data.flightsHandled + " at " + airport.Data.time + "s " + string.Join(" / ", airport.Log));
    float timeAtClear = airport.Data.time;
    var savedStage = new AirportModel(JsonSerializer.Deserialize<AirportData>(
        JsonSerializer.Serialize(airport.Data, contentOptions), contentOptions));
    Advance(savedStage, 1);
    Check(savedStage.CampaignCleared && savedStage.Data.time == timeAtClear &&
        savedStage.Data.score == airport.Data.score && savedStage.Data.campaignStage == stage,
        "a completed stage stops the clock and restores without awarding duplicate points");
}
Console.WriteLine("PASS selectable stages across nine airports, legacy migration, unlocks, replay, restoration, and complete flight loops");

var geographicSpurTimes = new List<float>();
foreach (var geographicSite in WorldAirports.Selectable)
{
    var projected = StartCampaignStage(19, geographicSite, 8);
    var geographic = projected.Geography;
    Check(geographic != null && IsValidSave(projected.Data) &&
        geographic.At(Entry).DistanceSquared(geographic.MainStart) < .00001f &&
        geographic.At(Exit).DistanceSquared(geographic.MainEnd) < .00001f &&
        geographic.At(AuxEntry).DistanceSquared(geographic.AuxStart) < .00001f,
        "runway access aligns with real strip coordinates: " + geographicSite);
    Check(geographic.Snap(geographic.At(AuxEntry).X, geographic.At(AuxEntry).Y) == AuxEntry &&
        projected.Data.gates.All(g => geographic.Snap(geographic.At(g.node).X, geographic.At(g.node).Y) == g.node),
        "projected runway and stand taps resolve to their simulated nodes: " + geographicSite);
    float projectedSpur = 0;
    for (int y = 1; y < 7; y++) projectedSpur += projected.TaxiLength(Node(X(AuxEntry), y), Node(X(AuxEntry), y + 1));
    geographicSpurTimes.Add(projectedSpur);

    var firstStage = StartCampaignStage(19, geographicSite, 1);
    for (int i = 0; i < 9000 && !firstStage.CampaignCleared && !firstStage.Ended; i++)
    {
        Dispatch(firstStage);
        firstStage.Tick();
        if (i % 20 == 0) Check(IsValidSave(firstStage.Data), "geographic play preserves reservations");
    }
    Check(firstStage.CampaignCleared, "the first stage is playable on the geographic map: " + geographicSite);
    var projectedSave = JsonSerializer.Deserialize<AirportData>(JsonSerializer.Serialize(projected.Data, contentOptions), contentOptions);
    Check(new AirportModel(projectedSave).MainRunwayLabel == projected.MainRunwayLabel, "map projection is preserved on restore");
}
Check(geographicSpurTimes.Max() - geographicSpurTimes.Min() > 2f && AirportGeography.For(AirportSite.Flat) == null,
    "airport geography changes actual taxi time while custom layouts retain the orthogonal grid");
Console.WriteLine("PASS real runway anchoring, touch coordinate round trips, taxi-distance variation and playable opening at all nine airports");

Check(AirportGeography.For(AirportSite.SanFrancisco).RunwaysCross &&
    !AirportGeography.For(AirportSite.HongKong).RunwaysCross && !AirportGeography.For(AirportSite.CharlesDeGaulle).RunwaysCross,
    "the San Francisco runway tracks intersect and the other new airfields use parallel strips");
var crossingAirfield = StartCampaignStage(45, AirportSite.SanFrancisco, 8);
crossingAirfield.Data.nextSpawn = 1000f;
crossingAirfield.Data.nextHelicopterAt = 1000f;
Check(crossingAirfield.Assign(1, 1), "start the first San Francisco arrival");
for (int i = 0; i < 2000 && crossingAirfield.FindFlight(1).state != FlightState.Ready; i++) crossingAirfield.Tick();
Check(crossingAirfield.Depart(1, useAuxiliary: true), "send the San Francisco departure to the crossing runway");
var crossingArrival = crossingAirfield.Spawn(false, true);
bool sawIntersectingDeparture = false, sawWaitingArrival = false;
for (int i = 0; i < 2400 && crossingAirfield.FindFlight(crossingArrival.id) != null; i++)
{
    if (crossingAirfield.RunwayFlight(true) != null && !sawIntersectingDeparture)
    {
        sawIntersectingDeparture = true;
        Check(crossingAirfield.Assign(crossingArrival.id, 2), "queue a conflicting arrival during the crosswind departure");
    }
    if (crossingAirfield.RunwayFlight(true) != null && crossingArrival.state == FlightState.LandingQueued)
        sawWaitingArrival = true;
    Check(crossingAirfield.RunwayFlight(true) == null || crossingAirfield.RunwayFlight(false) == null,
        "crossing strips never have simultaneous movements");
    if (crossingArrival.state == FlightState.Ready) crossingAirfield.Depart(crossingArrival.id);
    crossingAirfield.Tick();
}
Check(sawIntersectingDeparture && sawWaitingArrival && crossingAirfield.Data.flightsHandled == 2 && IsValidSave(crossingAirfield.Data),
    "San Francisco holds the conflicting arrival and later services it without deadlock");
Console.WriteLine("PASS San Francisco crossing-runway scheduling and parallel-map geometry");

foreach (var newSite in WorldAirports.Selectable.Skip(WorldAirports.OriginalAirportCount))
{
    var hardOpening = StartCampaignStage(19, newSite, 8);
    hardOpening.SetAutomation(true);
    for (int i = 0; i < 18000 && !hardOpening.CampaignCleared && !hardOpening.Ended; i++)
    {
        if (hardOpening.Data.reward) hardOpening.ClaimReward(hardOpening.RewardChoices()[0]);
        hardOpening.Tick();
    }
    Check(hardOpening.CampaignCleared, "the new airport's hard map completes with automatic dispatch: " + newSite +
        " · " + hardOpening.Data.flightsHandled + " departures · " + hardOpening.Data.time + "s");
}
Console.WriteLine("PASS playable two-runway Hard stage at all three added airports");

var normalWithoutPad = StartCampaignStage(21, AirportSite.Kansai, 7);
normalWithoutPad.Data.nextSpawn = 1000f;
Advance(normalWithoutPad, 50f, () => Dispatch(normalWithoutPad));
Check(!normalWithoutPad.AdvancedStandTypes && normalWithoutPad.Data.flights.All(flight => !flight.helicopter),
    "Normal keeps the fixed-wing traffic rules after the Hard helicopter arrival time");

var rotorcraftAirport = StartCampaignStage(21, AirportSite.Kansai, 8);
rotorcraftAirport.Data.nextSpawn = 1000f;
rotorcraftAirport.Data.nextHelicopterAt = 1000f;
var pad = rotorcraftAirport.Data.gates.Single(gate => gate.helipad);
var small = rotorcraftAirport.FindFlight(1);
var mediumAircraft = rotorcraftAirport.Spawn(true, true);
var largeAircraft = rotorcraftAirport.Spawn(true, true, large: true);
var heli = rotorcraftAirport.Spawn(false, true, helicopter: true);
var otherHeli = rotorcraftAirport.Spawn(false, true, helicopter: true);
Check(rotorcraftAirport.Data.gates.Where(gate => !gate.helipad).Select(gate => gate.TypeCode).Distinct().Count() == 3 &&
    rotorcraftAirport.AssignmentBlock(mediumAircraft, rotorcraftAirport.FindGate(1)) == GateAssignmentBlock.TooSmall &&
    rotorcraftAirport.AssignmentBlock(largeAircraft, rotorcraftAirport.FindGate(2)) == GateAssignmentBlock.TooSmall &&
    rotorcraftAirport.CanAssign(largeAircraft, rotorcraftAirport.Data.gates.Single(gate => gate.large)),
    "Hard marks S/M/L and enforces medium and heavy stand dimensions");
Check(!rotorcraftAirport.Assign(small.id, pad.id) && !rotorcraftAirport.Assign(heli.id, 1) &&
    rotorcraftAirport.Assign(heli.id, pad.id) && !rotorcraftAirport.Assign(otherHeli.id, pad.id),
    "a helipad exclusively reserves for one rotorcraft; a fixed-wing gate cannot receive helicopters");
Check(rotorcraftAirport.CancelLanding(heli.id) && rotorcraftAirport.Assign(heli.id, pad.id) &&
    rotorcraftAirport.Assign(small.id, 1), "pad reservations can be canceled before clearance");
rotorcraftAirport.Tick();
Check(heli.state == FlightState.PadLanding && small.state == FlightState.Landing &&
    rotorcraftAirport.RunwayFlight(false) == small && !heli.OnRunway && heli.route.Count == 0,
    "the helipad landing and a normal runway landing operate independently");

var heliRestored = new AirportModel(JsonSerializer.Deserialize<AirportData>(
    JsonSerializer.Serialize(rotorcraftAirport.Data, contentOptions), contentOptions));
Check(IsValidSave(heliRestored.Data) && heliRestored.FindGate(pad.id).owner == heli.id,
    "an airborne transition restores pad ownership alongside the runway");
Advance(heliRestored, 19f);
var landedHeli = heliRestored.FindFlight(heli.id);
Check(landedHeli.state == FlightState.Ready && !heliRestored.Depart(heli.id, useAuxiliary: true) &&
    heliRestored.Depart(heli.id) && !heliRestored.Assign(otherHeli.id, pad.id),
    "helicopters service at H1 and keep the pad reserved until they leave");
int handledBeforePadDeparture = heliRestored.Data.flightsHandled;
Advance(heliRestored, 5f);
Check(heliRestored.FindFlight(heli.id) == null && heliRestored.FindGate(pad.id).owner == 0 &&
    heliRestored.Data.flightsHandled == handledBeforePadDeparture + 1 && heliRestored.Assign(otherHeli.id, pad.id),
    "vertical departure awards once and makes the pad available again");

var scheduledRotorcraft = StartCampaignStage(22, AirportSite.Incheon, 10);
scheduledRotorcraft.Data.nextSpawn = 1000f;
scheduledRotorcraft.SetAutomation(true);
Advance(scheduledRotorcraft, 45f);
Check(scheduledRotorcraft.Data.flights.Exists(flight => flight.helicopter && flight.state == FlightState.PadLanding),
    "Hard timed traffic spawns helicopters and automatic dispatch sends them to H1");
Advance(scheduledRotorcraft, 24f);
Check(scheduledRotorcraft.Data.flights.All(flight => !flight.helicopter),
    "auto dispatch completes the rotorcraft turnaround");
Console.WriteLine("PASS Hard-only helipad, distinct stand types, incompatible assignments, independent runway and pad operations, restore and auto dispatch");

var fukuoka = AirportMission.Fukuoka;
var freeOperations = new AirportModel(31, AirportSite.Incheon, AirportDifficulty.Expert);
var beforeMission = JsonSerializer.Serialize(freeOperations.Data, contentOptions);
var challenge = StartMission(fukuoka);
Check(challenge.Data.site == AirportSite.Fukuoka && challenge.Data.gates.Count == 2 &&
    challenge.MissionForecast() == (1, 1, 23f), "mission opens with the planned gates and next-minute traffic");
var baselineTraffic = new List<(float Time, bool Medium)> { (0, challenge.FindFlight(1).medium) };
var ignoredMission = StartMission(fukuoka);
Check(!challenge.EditTaxiway(EdgeKey(Entry, Node(5, 9)), -1) &&
    !challenge.CanBuildGate(Node(11, 6), false) && !challenge.SetAutomation(true),
    "two-gate challenge keeps its layout fixed and requires player clearance");
for (int i = 0; i < 6000 && !challenge.MissionFinished; i++)
{
    Dispatch(challenge);
    int before = challenge.Data.nextId;
    challenge.Tick();
    if (challenge.Data.nextId > before)
        baselineTraffic.Add((challenge.Data.time, challenge.FindFlight(before).medium));
    if (i % 20 == 0) Check(IsValidSave(challenge.Data), "mission traffic reservations remain valid");
}
Check(challenge.MissionCleared && challenge.Data.flightsHandled == fukuoka.Arrivals.Length &&
    challenge.Data.diversions == 0 && challenge.Data.time < fukuoka.Deadline &&
    challenge.MissionClearanceDelay <= fukuoka.ClearanceGoal && !challenge.Data.reward,
    $"prompt manual clearances complete the challenge and bonus ({challenge.Data.flightsHandled} flights, {challenge.Data.time}s)");
float finishTime = challenge.Data.time;
Advance(challenge, 10);
Check(challenge.Data.time == finishTime && challenge.Data.flightsHandled == fukuoka.Arrivals.Length,
    "the mission clock and score stop at completion");
var replayTraffic = new List<(float Time, bool Medium)> { (0, ignoredMission.FindFlight(1).medium) };
for (int i = 0; i < 6000 && !ignoredMission.MissionFinished; i++)
{
    foreach (var waiting in ignoredMission.Data.flights)
    {
        if (waiting.state != FlightState.Holding) continue;
        foreach (var available in ignoredMission.Data.gates)
            if (ignoredMission.Assign(waiting.id, available.id)) break;
    }
    int before = ignoredMission.Data.nextId;
    ignoredMission.Tick();
    if (ignoredMission.Data.nextId > before)
        replayTraffic.Add((ignoredMission.Data.time, ignoredMission.FindFlight(before).medium));
}
Check(baselineTraffic.SequenceEqual(replayTraffic) && baselineTraffic.Count == fukuoka.Arrivals.Length,
    "successful and unsuccessful runs receive exactly the same fixed schedule");
Check(ignoredMission.MissionFinished && !ignoredMission.MissionCleared &&
    ignoredMission.MissionBottleneck().Cause == Bottleneck.Gates && ignoredMission.MissionBottleneck().Seconds > 10f,
    "leaving serviced aircraft at gates calls out gate availability as the bottleneck");
Check(beforeMission == JsonSerializer.Serialize(freeOperations.Data, contentOptions),
    "mission traffic does not mutate another active airport");
Console.WriteLine($"PASS Fukuoka mission: six departures in {finishTime:0}s, fixed replay, clean bonus, and gate bottleneck");

Check(AirportMission.Selectable.Select(mission => mission.Site).SequenceEqual(WorldAirports.Selectable.Take(WorldAirports.OriginalAirportCount)) &&
    AirportMission.Selectable.Select(mission => mission.ProgressKey).Distinct().Count() == AirportMission.Selectable.Length,
    "the original six challenges and their completion keys remain in order");
foreach (var scenario in AirportMission.Selectable.Where(mission => mission != fukuoka))
{
    var operation = StartMission(scenario);
    Check(IsValidSave(operation.Data) && !operation.GateToolsAvailable && !operation.SetAutomation(true),
        "mission begins with a valid fixed apron and manual dispatch");
    if (scenario.WorkZone is { } closure)
    {
        var detour = new List<int>();
        Check(operation.ConnectedStageGates() == 0 && operation.TaxiwayToolsAvailable &&
            operation.Plan(closure.A, closure.B, detour) < 0 && !operation.BuildTaxiway(detour, 1),
            "work zone blocks both route planning and direct reconstruction");
        int belowA = Node(X(closure.A), Y(closure.A) - 1);
        int belowB = Node(X(closure.B), Y(closure.B) - 1);
        int detourCost = operation.Plan(closure.A, belowA, detour);
        Check(operation.BuildTaxiway(detour, detourCost), "link first side of detour");
        detourCost = operation.Plan(belowA, belowB, detour);
        Check(operation.BuildTaxiway(detour, detourCost), "connect around closed segment");
        detourCost = operation.Plan(belowB, closure.B, detour);
        Check(operation.BuildTaxiway(detour, detourCost) && operation.MissionObjectiveProgress == 1 &&
            operation.ConnectedStageGates() == operation.Data.gates.Count && operation.Data.budget == 4,
            "detour restores two-way access and uses the advertised budget");
    }
    DispatchChallenge(operation, protectMedium: true);
    Check(operation.MissionCleared && operation.MissionObjectiveProgress >= scenario.Target,
        scenario.Title + " is playable: " + operation.Data.flightsHandled + " flights, objective " +
        operation.MissionObjectiveProgress + " at " + operation.Data.time + "s. " + string.Join(" / ", operation.Log));
    Console.WriteLine("PASS " + scenario.Title + " at " + operation.Data.time.ToString("0") + "s including its objective");
}

var crowdedIncheon = StartMission(AirportMission.At(AirportSite.Incheon));
DispatchChallenge(crowdedIncheon, protectMedium: false);
Check(crowdedIncheon.MissionFinished && crowdedIncheon.Data.flightsHandled == crowdedIncheon.Mission.Arrivals.Length &&
    !crowdedIncheon.MissionCleared && crowdedIncheon.MissionObjectiveProgress < crowdedIncheon.Mission.Target,
    "occupying Incheon’s medium stand with a small aircraft can miss the objective even when every flight departs: " +
    crowdedIncheon.Data.flightsHandled + " departed, objective " + crowdedIncheon.MissionObjectiveProgress);
Console.WriteLine("PASS Incheon clears only when the medium-stand priority objective is met");

static void DispatchChallenge(AirportModel operation, bool protectMedium)
{
    var scenario = operation.Mission;
    var used = new HashSet<int>();
    for (int i = 0; i < 8000 && !operation.MissionFinished; i++)
    {
        foreach (var flight in operation.Data.flights)
        {
            if (flight.state != FlightState.Ready) continue;
            operation.Depart(flight.id, scenario.Objective == MissionObjective.AuxiliaryDepartures);
        }
        foreach (var flight in operation.Data.flights)
        {
            if (flight.state != FlightState.Holding) continue;
            Gate preferred = null;
            int bestCost = int.MaxValue;
            foreach (var gate in operation.Data.gates)
            {
                if (!operation.CanAssign(flight, gate)) continue;
                int gateCost = scenario.Objective == MissionObjective.SeparateStands && !used.Contains(gate.id) ? -100 :
                    scenario.Objective == MissionObjective.WestTerminal && operation.GateTerminal(gate) == 'B' ? -100 : 0;
                if (!flight.medium && gate.medium) gateCost += protectMedium ? 10 : -10;
                if (gateCost >= bestCost) continue;
                preferred = gate;
                bestCost = gateCost;
            }
            if (preferred != null && operation.Assign(flight.id, preferred.id)) used.Add(preferred.id);
        }
        operation.Tick();
        if (i % 20 == 0) Check(IsValidSave(operation.Data), "mission respects airport reservations");
    }
}

foreach (var terrain in new[] { AirportSite.Flat, AirportSite.Kansai })
{
    var design = OpenWorkshopLayout(NewWorkshopLayout(terrain), 64);
    Check(design.WorkshopReady && design.Data.flights.Count == 0 && !design.RemoveWorkshopGate(1),
        "both workshop sites have a usable two-gate starter layout");
    Advance(design, 10);
    Check(design.Data.time == 0 && design.Data.flights.Count == 0,
        "design time and aircraft stay frozen until a schedule starts");

    var startingTraffic = RunWorkshop(design, WorkshopSchedule.All[2]).ReadWorkshopResult();
    var workshopPath = new List<int>();
    int linkCost = design.Plan(Node(18, 7), Node(18, 5), workshopPath);
    Check(linkCost > 0 && design.BuildTaxiway(workshopPath, linkCost) && design.BuildGate(Node(18, 5), true) &&
        design.BuildFacility(AirportFacility.TerminalB) && !design.CanBuildFacility(AirportFacility.DepartureRunway),
        "the workshop can place more stands and terminals, with one fixed runway");
    Check(design.EditTaxiway(EdgeKey(Exit, Node(20, 9)), -1) &&
        StartWorkshopTrial(design, WorkshopSchedule.All[0]) == null,
        "an incomplete taxi network is editable but cannot launch a test");
    linkCost = design.Plan(Exit, Node(20, 9), workshopPath);
    Check(design.BuildTaxiway(workshopPath, linkCost) && design.WorkshopReady, "repair restores trial eligibility");

    var blueprint = new AirportBlueprint { name = AirportBlueprint.NameOrDefault("  My layout  ", 0), layout = design.SnapshotWorkshopLayout() };
    blueprint.InitializeResults();
    Check(blueprint.IsValid() && blueprint.name == "My layout", "blueprint records the edited, named layout");
    foreach (var schedule in WorkshopSchedule.All)
    {
        var firstTrial = RunWorkshop(design, schedule);
        var second = RunWorkshop(design, schedule);
        var report = firstTrial.ReadWorkshopResult();
        var repeat = second.ReadWorkshopResult();
        Check(firstTrial.Data.nextId == second.Data.nextId && report.departures == repeat.departures &&
            report.diversions == repeat.diversions && report.taxiWait == repeat.taxiWait,
            "replaying a fixed schedule yields identical results under automatic dispatch");
        Check(!firstTrial.Data.reward && firstTrial.Data.budget == 0 && !firstTrial.GateToolsAvailable && !firstTrial.TaxiwayToolsAvailable &&
            design.Data.flights.Count == 0 && design.Data.time == 0, "a trial never changes the layout or grants campaign rewards");
        if (schedule == WorkshopSchedule.All[2])
            Check(startingTraffic.departures != report.departures || startingTraffic.taxiWait != report.taxiWait,
                "checking the same peak schedule on two layouts records the effect of the new stand and west terminal");
        if (schedule == WorkshopSchedule.All[0])
        {
            Check(report.recorded && report.departures >= 4 && firstTrial.Data.time == WorkshopSchedule.Duration,
                "the starting airfield can run five minutes of small-aircraft traffic");
            blueprint.previousRuns[0] = report;
        }
    }
    string payload = JsonSerializer.Serialize(blueprint, contentOptions);
    var savedBlueprint = JsonSerializer.Deserialize<AirportBlueprint>(payload, contentOptions);
    Check(savedBlueprint.IsValid() && savedBlueprint.previousRuns[0].recorded && !savedBlueprint.previousRuns[1].recorded &&
        savedBlueprint.layout.gates.Count == 3 && savedBlueprint.layout.extraTerminals == 1,
        "the slot can restore its plan and stores trial statistics separately per schedule");
    int beforeRemoval = design.Data.budget;
    Check(design.RemoveWorkshopGate(3) && blueprint.layout.gates.Count == 3 && design.Data.gates.Count == 2 &&
        design.Data.budget == beforeRemoval && IsValidSave(design.Data),
        "removing a gate neither creates credits nor mutates the saved snapshot");
    savedBlueprint.version++;
    Check(!savedBlueprint.IsValid(), "incompatible blueprint revisions are ignored");
}
Console.WriteLine("PASS workshop terrain, design tools, trial eligibility, six fixed schedule runs and replay, layout and result serialization");

static AirportModel RunWorkshop(AirportModel design, WorkshopSchedule schedule)
{
    var trial = StartWorkshopTrial(design, schedule);
    for (int i = 0; i < 6100 && !trial.WorkshopTrialFinished; i++)
    {
        trial.Tick();
        if (i % 20 == 0) Check(IsValidSave(trial.Data), "workshop traffic reservation invariant");
    }
    Check(trial.WorkshopTrialFinished && trial.Data.flightsHandled > 0, "the trial stops and processes real aircraft");
    return trial;
}

var economy = new WorkshopEconomy();
var moneyAirport = StartCampaignStage(31, AirportSite.Incheon, 1);
Check(economy.RecordClear(moneyAirport, () => true) == 0 &&
    economy.RecordClear(StartMission(AirportMission.Fukuoka), () => true) == 0, "only cleared numbered stages pay credits");
var journalFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airport-credit-test-" + Guid.NewGuid());
try
{
    var journal = new SessionJournal(journalFolder);
    bool SaveEconomy() => economy.IsValid() && journal.Store(JsonSerializer.Serialize(economy, contentOptions));
    var starter = new AirportBlueprint { name = "Seoul Field", layout = NewWorkshopLayout(AirportSite.Flat) };
    starter.InitializeResults();
    Check(economy.StoreAirport(0, starter, economy.credits, SaveEconomy) && economy.credits == 0,
        "starter facilities are free and creation does not mint credits");
    var walletDesign = OpenWorkshopLayout(starter.layout, economy.credits);
    var layoutRoute = new List<int>();
    int price = walletDesign.Plan(Node(18, 7), Node(18, 5), layoutRoute);
    Check(price > 0 && !walletDesign.BuildTaxiway(layoutRoute, price), "purchases are blocked without earned credits");
    for (int i = 0; i < 6000 && !moneyAirport.CampaignCleared; i++)
    {
        Dispatch(moneyAirport);
        moneyAirport.Tick();
    }
    Check(moneyAirport.CampaignCleared && economy.RecordClear(moneyAirport, () => false) == -1 &&
        economy.credits == 0 && economy.Cleared(AirportSite.Incheon) == 0,
        "failed storage rolls back the unlock and reward as one operation");
    Check(economy.RecordClear(moneyAirport, SaveEconomy) == 12 && economy.RecordClear(moneyAirport, SaveEconomy) == 0 &&
        economy.credits == 12 && economy.Cleared(AirportSite.Incheon) == 1 && economy.Cleared(AirportSite.Haneda) == 0,
        "a first clear earns a single per-airport stage award and retry after storage failure cannot duplicate it");
    Check(economy.ImportProgress(AirportSite.Haneda, 8) && !economy.ImportProgress(AirportSite.Haneda, 8) &&
        economy.credits == 12 + 4 * 12 + 3 * 18 + 25, "legacy progress grants each tier once");

    int originalCredits = economy.credits;
    walletDesign = OpenWorkshopLayout(starter.layout, originalCredits);
    Check(walletDesign.BuildTaxiway(layoutRoute, price) && walletDesign.BuildGate(Node(18, 5), false) &&
        walletDesign.BuildFacility(AirportFacility.TerminalB), "credits pay for taxiways, gates and terminals");
    var purchased = starter.WithLayout(walletDesign.SnapshotWorkshopLayout());
    Check(!economy.StoreAirport(0, purchased, walletDesign.Data.budget, () => false) &&
        economy.AirportAt(0).layout.gates.Count == 2 && economy.credits == originalCredits,
        "a failed save keeps both the old airfield and the old balance");
    Check(economy.StoreAirport(0, purchased, walletDesign.Data.budget, SaveEconomy) &&
        economy.credits == originalCredits - price - walletDesign.GateCost(false) - AirportModel.FacilityCost(AirportFacility.TerminalB),
        "a successful purchase saves the exact charge and the facility together");

    var recoveredJournal = new SessionJournal(journalFolder);
    WorkshopEconomy recoveredEconomy = null;
    recoveredJournal.Load(json =>
    {
        var profile = JsonSerializer.Deserialize<WorkshopEconomy>(json, contentOptions);
        if (!profile.IsValid()) return false;
        recoveredEconomy = profile;
        return true;
    });
    Check(recoveredEconomy != null && recoveredEconomy.credits == economy.credits &&
        recoveredEconomy.AirportAt(0).layout.extraTerminals == 1 && recoveredEconomy.AirportAt(0).layout.gates.Count == 3 &&
        OpenWorkshopLayout(NewWorkshopLayout(AirportSite.Kansai), recoveredEconomy.credits).Data.budget == economy.credits,
        "restarting restores the paid build and shares the same balance across airports");
    var originalProfile = JsonSerializer.Deserialize<WorkshopEconomy>(JsonSerializer.Serialize(economy, contentOptions), contentOptions);
    Array.Resize(ref originalProfile.clearedStages, WorldAirports.OriginalAirportCount);
    Check(originalProfile.AddNewAirports() && !originalProfile.AddNewAirports() && originalProfile.IsValid() &&
        originalProfile.credits == economy.credits && originalProfile.AirportAt(0).layout.gates.Count == 3 &&
        originalProfile.Cleared(AirportSite.Haneda) == 8 && originalProfile.Cleared(AirportSite.SanFrancisco) == 0 &&
        originalProfile.Cleared(AirportSite.HongKong) == 0 && originalProfile.Cleared(AirportSite.CharlesDeGaulle) == 0,
        "six-airport saves extend to nine and retain the prior credits, installed facilities and stage progress");
    Check(!economy.StoreAirport(0, starter, economy.credits + 1, SaveEconomy), "a layout save cannot mint currency");
}
finally
{
    if (System.IO.Directory.Exists(journalFolder)) System.IO.Directory.Delete(journalFolder, true);
}
Console.WriteLine("PASS campaign first-clear credits, legacy awards, shared balance, and atomic construction purchase and restoration");

var model = new AirportModel(42);
Check(model.Assign(1, 1), "first flight assignment");
Check(!model.Assign(model.Spawn(true, true).id, 1), "reserved gate");
Check(model.Assign(2, 2), "medium gate");
Advance(model, 160, () => Dispatch(model));
Check(model.Data.flightsHandled >= 4 && model.Data.diversions == 0, "full flight cycles");
Check(model.Data.score > 0, "departure reward");
Console.WriteLine("PASS full cycles, gate and runway safety");

// Mirror the reported manual sequence without auto-dispatch or facility changes.
foreach (int seed in new[] { 21, 42, 1337 })
{
    var manual = new AirportModel(seed);
    int completed = 0;
    manual.Cue += cue => { if (cue == AirportCue.Departure) completed++; };

    void Until(Func<bool> condition, string failure)
    {
        for (int i = 0; i < 2400 && !condition(); i++)
        {
            manual.Tick();
            Check(IsValidSave(manual.Data), "manual sequence violated traffic or save invariants");
        }
        Check(condition(), failure);
    }

    Check(manual.Assign(1, 1), "clear first arrival");
    Until(() => manual.FindFlight(2)?.state == FlightState.Holding, "second arrival enters holding");
    Check(manual.Assign(2, 2), "clear second arrival");
    Until(() => manual.FindFlight(1)?.state == FlightState.Ready && manual.FindFlight(2)?.state == FlightState.Ready,
        "two arrivals land and complete service");
    Check(manual.Depart(1), "clear first departure");
    Until(() => manual.Data.flightsHandled == 1, "first departure clears runway");
    Until(() => manual.FindFlight(3)?.state == FlightState.Holding, "third arrival enters holding");
    Check(manual.Assign(3, 1), "clear third arrival into the vacated gate");
    Until(() => manual.FindFlight(3)?.state == FlightState.Ready, "third landing and service complete");
    Check(manual.Depart(2) && manual.Depart(3), "accept further clearances after third arrival");
    Until(() => manual.Data.flightsHandled == 3, "both remaining aircraft depart");
    Check(completed == 3 && !manual.RunwayOccupied && manual.FindGate(1).owner == 0 &&
        manual.FindGate(2).owner == 0, "exactly three departures with runway and both gates released");
}
Console.WriteLine("PASS manual sequence: two arrivals, departure, third arrival, and continued clearances");

var gateGuide = new AirportModel(79);
var approaching = gateGuide.Spawn(false);
Check(gateGuide.AssignmentBlock(approaching, gateGuide.FindGate(1)) == GateAssignmentBlock.WaitForHolding,
    "approaching aircraft cannot reserve a highlighted gate yet");
Check(gateGuide.EditTaxiway(EdgeKey(Node(9, 6), Node(9, 5)), -1) &&
    gateGuide.AssignmentBlock(gateGuide.FindFlight(1), gateGuide.FindGate(1)) == GateAssignmentBlock.Disconnected,
    "disconnected gates are excluded from the guide and report the route problem");
var cancellation = new AirportModel(77);
cancellation.Data.nextSpawn = 10000;
cancellation.Data.runwayAvailableAt = 24;
var holding = cancellation.FindFlight(1);
var smallGate = cancellation.FindGate(1);
var mediumGate = cancellation.FindGate(2);
var largeArrival = cancellation.Spawn(true, true, true);
Check(cancellation.AssignmentBlock(largeArrival, smallGate) == GateAssignmentBlock.TooSmall,
    "target guides and tap feedback agree on aircraft size");
Check(cancellation.Assign(holding.id, smallGate.id) &&
    cancellation.AssignmentBlock(largeArrival, smallGate) == GateAssignmentBlock.InUse, "assigned gate is unavailable");
Advance(cancellation, 2f);
float fuelBeforeCancel = holding.fuel;
Check(cancellation.CancelLanding(holding.id) && holding.state == FlightState.Holding && holding.gate == 0 &&
    holding.route.Count == 0 && smallGate.owner == 0 && holding.fuel == fuelBeforeCancel &&
    !cancellation.CancelLanding(holding.id) && IsValidSave(cancellation.Data),
    "undo releases the gate once without refilling fuel or occupying the runway");
Check(cancellation.Assign(holding.id, mediumGate.id) && cancellation.CancelLanding(holding.id),
    "a manual reassignment can override the automatic dispatch delay");
cancellation.Data.flightsHandled = 1;
Check(cancellation.SetAutomation(true), "enable post-cancellation automation");
var restoredClearance = new AirportModel(JsonSerializer.Deserialize<AirportData>(
    JsonSerializer.Serialize(cancellation.Data, contentOptions), contentOptions));
Advance(restoredClearance, 4);
Check(restoredClearance.FindFlight(holding.id).state == FlightState.Holding,
    "automatic dispatch honors the cooldown after saving and resuming");
Advance(restoredClearance, 5.5f);
Check(restoredClearance.FindFlight(holding.id).state == FlightState.LandingQueued,
    "automatic dispatch may resume after the cooldown");
Advance(restoredClearance, 15);
Check(restoredClearance.FindFlight(holding.id).state == FlightState.Landing &&
    !restoredClearance.CancelLanding(holding.id) && restoredClearance.RunwayOccupied,
    "aircraft retain their runway and gate reservation after landing starts");
Console.WriteLine("PASS map gate eligibility, safe cancellation, and automatic reassignment after restore");

model = new AirportModel(44);
var first = model.FindFlight(1);
var medium = model.Spawn(true, true);
Check(!model.Assign(medium.id, 1), "gate too small");
Check(model.Assign(first.id, 1), "compatible gate");
Check(!model.EditTaxiway(EdgeKey(Node(9, 6), Node(9, 5)), -1), "reserved route protected");
Check(model.EditTaxiway(EdgeKey(Node(15, 6), Node(15, 5)), 2), "one way applied");
Check(!model.Assign(medium.id, 2), "route must support arrival and departure");
Check(model.EditTaxiway(EdgeKey(Node(15, 6), Node(15, 5)), 0), "restore taxi directions");
var plan = new List<int>();
int cost = model.Plan(Node(17, 7), Node(17, 5), plan);
Check(cost == 2 && model.BuildTaxiway(plan, cost) && model.BuildGate(Node(17, 5), true), "expand apron");
Check(model.Data.budget == 10, "deduct construction costs");
Console.WriteLine("PASS gate size, protected segments, one-way routing and paid construction");

model = new AirportModel(41);
var west = model.FindFlight(1);
var east = model.Spawn(false, true);
Check(model.Assign(west.id, 1) && model.Assign(east.id, 2), "prepare blocked flights");
west.node = Node(13, 7);
west.state = FlightState.TaxiIn;
west.route = new List<int> {Node(12, 7), Node(11, 7), Node(10, 7), Node(9, 7), Node(9, 6), Node(9, 5)};
east.node = Node(12, 7);
east.state = FlightState.TaxiIn;
east.route = new List<int> {Node(13, 7), Node(14, 7), Node(15, 7), Node(15, 6), Node(15, 5)};
model = new AirportModel(model.Data);
Advance(model, 8);
Check(model.Deadlock.Count == 1, "cycle must be highlighted");
Check(west.node == Node(13, 7) && east.node == Node(12, 7), "aircraft cannot cross an occupied node");
foreach (var (a, b) in new[] {(Node(12,7),Node(12,8)),(Node(12,8),Node(15,8)),(Node(15,8),Node(15,7))})
    Check(model.BuildTaxiway(plan, model.Plan(a, b, plan)), "bypass built");
Advance(model, 15);
Check(model.Deadlock.Count == 0 && west.node == Node(9,5) && east.node == Node(15,5), "bypass resolves deadlock");
Console.WriteLine("PASS deadlock detection and bypass");

model = new AirportModel(42);
Check(model.Assign(1, 1), "save in progress");
Advance(model, 1);
var options = new JsonSerializerOptions { IncludeFields = true };
string json = JsonSerializer.Serialize(model.Data, options);
var snapshot = JsonSerializer.Deserialize<AirportData>(json, options);
Check(IsValidSave(snapshot), "mid-landing save serializable");
var restored = new AirportModel(snapshot);
Advance(model, 120, () => Dispatch(model));
Advance(restored, 120, () => Dispatch(restored));
Check(JsonSerializer.Serialize(model.Data, options) == JsonSerializer.Serialize(restored.Data, options), "deterministic restored run");
snapshot.taxiways.Add(snapshot.taxiways[0]);
Check(!IsValidSave(snapshot), "duplicate segment rejected");
Console.WriteLine("PASS mid-flight restore, deterministic replay and invalid save");

model = new AirportModel(123);
model.Data.reward = true;
model.Tick();
Check(model.Data.time == 0, "reward pauses clock");
model.ClaimReward(RewardOption.Service);
model.ClaimReward(RewardOption.Gates);
Check(model.Data.serviceFactor == .8f && model.Data.gateCredits == 0, "only one reward");
Advance(model, 490);
Check(model.Ended && model.Data.diversions > 0 && model.Data.score >= 0, "neglect leads to operational failure");
Console.WriteLine("PASS rewards and game over");

bool reachedEndless = false;
foreach (int seed in new[] {42, 123, 500})
{
    model = new AirportModel(seed);
    int[] spurs = {11, 17, 7, 18};
    int nextExpansion = 0;
    int ticks = (int)(1200 / Step);
    for (int i = 0; i < ticks && !model.Ended; i++)
    {
        if (nextExpansion < spurs.Length && model.Data.time > 85 + nextExpansion * 95 && model.Data.budget >= 15)
        {
            int x = spurs[nextExpansion];
            if (model.BuildTaxiway(plan, model.Plan(Node(x, 7), Node(x, 5), plan)) && model.BuildGate(Node(x, 5), nextExpansion % 2 == 0))
                nextExpansion++;
        }
        Dispatch(model);
        model.Tick();
        if (i % 20 == 0) Check(IsValidSave(model.Data), "long run invariants");
    }
    Check(model.Data.time >= 600 && model.Data.flightsHandled >= 28 && model.Data.gates.Count == 6, "unfair initial difficulty curve");
    reachedEndless |= model.StageIndex == AirportModel.StageCount;
    Console.WriteLine($"PASS paced expansion, seed {seed}: {model.Data.time/60:0.0} min, {model.Data.flightsHandled} flights");
}
Check(reachedEndless, "a full run with paced gate expansion can clear stage ten");

model = new AirportModel(67);
model.Data.nextSpawn = 1000;
Check(model.Assign(1, 1), "reserve A1");
int entryLink = EdgeKey(Node(5, 9), Entry);
Check(!model.EditTaxiway(entryLink, -1), "reserved arrival must retain its outbound route");
Advance(model, 45);
Check(model.FindFlight(1).state == FlightState.Ready, "flight serviced");
Check(!model.EditTaxiway(entryLink, 2), "parked flight must retain its outbound route");
Check(model.Depart(1), "departure accepted after protected edits");
Advance(model, 24);
Check(model.FindFlight(1) == null && model.FindGate(1).owner == 0 &&
    model.Data.flightsHandled == 1 && model.Data.score == 85, "single award after runway and gate release");
Check(model.EditTaxiway(entryLink, -1), "unused edge can still be removed");
Console.WriteLine("PASS reserved and parked flights retain viable departures");

model = new AirportModel(96);
first = model.FindFlight(1);
first.state = FlightState.LandingQueued;
Check(!IsValidSave(model.Data), "landing queue without a reserved gate is rejected");
first.state = FlightState.Holding;
Check(model.Assign(first.id, 1), "valid assignment");
model.Tick();
first.next = -1;
Check(!IsValidSave(model.Data), "landing without an exit reservation is rejected");
Console.WriteLine("PASS corrupt state snapshots are rejected");

for (int session = 0; session < 3; session++)
{
    model = new AirportModel(271 + session);
    Check(model.Data.rating == 100 && model.Data.score == 0 && model.Data.flightsHandled == 0 &&
        model.Data.gates.Count == 2 && model.Data.flights.Count == 1, "fresh session has only starter progress");
    model.Data.nextSpawn = 1000;
    Check(model.Assign(1, 1), "assign starter");
    Advance(model, 45);
    Check(model.Depart(1), "clear starter");
    Advance(model, 1.5f);
    Check(model.FindGate(1).owner == 0, "pushback releases the stand");
    var second = model.Spawn(false, true);
    Check(model.Assign(second.id, 1), "reuse the stand while the first plane is still taxiing");
    model.Data.runwayAvailableAt = model.Data.time + 1.5f;
    Advance(model, 20);
    Check(model.FindFlight(1) == null && model.FindGate(1).owner == second.id, "first departure must not clear the second plane's reservation");
    Advance(model, 25, () => Dispatch(model));
    Advance(model, 30, () => Dispatch(model));
    Check(model.Data.flightsHandled == 2 && model.Data.score == 170, "two flights counted exactly once");
}
Console.WriteLine("PASS repeated fresh sessions, shared gate turnover and once-only scoring");

model = new AirportModel(888);
model.Data.nextSpawn = 1000;
first = model.FindFlight(1);
Check(model.Assign(1, 1), "assign flight for legacy disconnected layout");
first.state = FlightState.Waiting;
first.node = Node(20, 9);
first.route.Clear();
int brokenLink = EdgeKey(Node(20, 9), Node(20, 8));
model.Data.taxiways.RemoveAll(edge => edge.Key == brokenLink);
model = new AirportModel(model.Data);
Advance(model, 6);
Check(model.HasDisconnectedTraffic && model.Data.rating == 100, "brief traffic disruptions must not cost rating");
Advance(model, 14);
Check(model.Data.rating < 100, "sustained disconnected traffic must count");
Check(model.BuildTaxiway(plan, model.Plan(Node(20, 9), Node(20, 8), plan)), "repair missing link");
Advance(model, 20);
Check(!model.HasDisconnectedTraffic && first.state == FlightState.Servicing, "stranded aircraft resumed safely");
var duplicateLink = new List<int> {Node(17, 7), Node(17, 6), Node(17, 7)};
Check(!model.BuildTaxiway(duplicateLink, 2) && IsValidSave(model.Data), "duplicate link cannot corrupt the model");
Console.WriteLine("PASS disconnected traffic recovery and atomic construction");

model = new AirportModel(223);
Check(!model.SetAutomation(true), "first flight is a manual tutorial");
Check(model.Assign(1, 1), "manual arrival");
Advance(model, 42);
Check(model.Depart(1), "manual departure");
Advance(model, 24);
Check(model.Data.flightsHandled == 1 && model.SetAutomation(true), "dispatch unlocks after one manual cycle");
int menuActions = 0;
Advance(model, 125, () =>
{
    if (!model.Data.reward) return;
    model.ClaimReward(model.RewardChoices()[0]);
    menuActions++;
});
Check(model.Data.flightsHandled >= 4 && menuActions <= 2, "automatic operation without per-flight clearance");
var automatedSave = JsonSerializer.Deserialize<AirportData>(JsonSerializer.Serialize(model.Data, options), options);
Check(IsValidSave(automatedSave) && automatedSave.automatic, "automation survives save and restore");
Console.WriteLine("PASS manual learning loop, optional automatic dispatch and saved policy");

static AirportModel GateScenario(GatePolicy policy, out Flight light, out Flight heavy)
{
    var airport = new AirportModel(66);
    airport.Data.nextSpawn = 1000;
    Check(airport.Assign(1, 1), "reserve small stand");
    Advance(airport, 24);
    light = airport.Spawn(false, true);
    light.fuel = 40;
    heavy = airport.Spawn(true, true);
    airport.Data.flightsHandled = 1;
    airport.Data.gatePolicy = policy;
    Check(airport.SetAutomation(true), "enable gate policy");
    airport.Tick();
    return airport;
}
var quick = GateScenario(GatePolicy.QuickTurnaround, out var quickLight, out var quickHeavy);
var protectedGates = GateScenario(GatePolicy.ProtectMedium, out var protectedLight, out var protectedHeavy);
Check(quickLight.gate == 2 && quickHeavy.state == FlightState.Holding, "quick policy can occupy the only medium stand with a small aircraft");
Check(protectedLight.state == FlightState.Holding && protectedHeavy.gate == 2, "protection preserves the medium stand");
Check(IsValidSave(quick.Data) && IsValidSave(protectedGates.Data), "gate policy results maintain reservations");
Console.WriteLine("PASS real gate compatibility trade-off under both automatic policies");

static AirportModel RunwayScenario(RunwayPolicy policy, float arrivalFuel = 60)
{
    var model = new AirportModel(78);
    model.Data.nextSpawn = 1000;
    Check(model.Assign(1, 1), "prepare departing aircraft");
    var departure = model.FindFlight(1);
    departure.outbound = true;
    departure.node = Entry;
    departure.state = FlightState.TakeoffQueued;
    departure.route.Clear();
    model.FindGate(1).owner = 0;
    var arrival = model.Spawn(true, true);
    arrival.fuel = arrivalFuel;
    Check(model.Assign(arrival.id, 2), "queue arrival");
    model.Data.policy = policy;
    return new AirportModel(model.Data);
}
var arrivalsFirst = RunwayScenario(RunwayPolicy.Arrivals);
var departuresFirst = RunwayScenario(RunwayPolicy.Departures);
arrivalsFirst.Tick();
departuresFirst.Tick();
Check(arrivalsFirst.FindFlight(2).state == FlightState.Landing && arrivalsFirst.FindFlight(1).state == FlightState.TakeoffQueued,
    "arrival priority delays takeoff");
Check(departuresFirst.FindFlight(1).state == FlightState.TakingOff && departuresFirst.FindFlight(2).state == FlightState.LandingQueued,
    "departure priority delays landing");
var emergency = RunwayScenario(RunwayPolicy.Departures, 3);
emergency.Tick();
Check(emergency.FindFlight(2).state == FlightState.Landing, "urgent aircraft override the priority bias");
Advance(arrivalsFirst, 4);
Check(arrivalsFirst.Data.rating == 100, "ordinary transient runway queues do not cost rating");
var runwayChoked = RunwayScenario(RunwayPolicy.Balanced);
runwayChoked.Data.runwayAvailableAt = 100;
Advance(runwayChoked, 30);
Check(runwayChoked.Data.runwayPressure > 0 && runwayChoked.CurrentBottleneck == Bottleneck.Runway &&
    runwayChoked.EndReason.Contains("Runway queues"), "runway diagnosis with spare gate capacity");
Console.WriteLine("PASS runway policy ordering, urgent override and sustained runway bottleneck");

model = new AirportModel(99);
model.Data.nextSpawn = 1000;
for (int i = 0; i < 3; i++) model.Spawn(false);
Advance(model, 5);
Check(model.HoldingCount == 3 && model.FindFlight(4).OutsideHolding && model.Data.rating == 100, "finite holding slots with short queue tolerance");
model.Data.flightsHandled = 10;
model.Data.reward = true;
Check(!model.ClaimReward(RewardOption.Service), "unoffered rewards cannot be claimed");
Check(model.ClaimReward(RewardOption.Holding) && !model.ClaimReward(RewardOption.Runway), "only one reward is applied");
model.Tick();
Check(model.HoldingCount == 4 && !model.FindFlight(4).OutsideHolding, "holding upgrade admits the waiting aircraft");
var baseRunway = RunwayScenario(RunwayPolicy.Departures);
var upgradedRunway = RunwayScenario(RunwayPolicy.Departures);
upgradedRunway.Data.flightsHandled = 10;
upgradedRunway.Data.reward = true;
Check(upgradedRunway.ClaimReward(RewardOption.Runway), "runway offer available");
Advance(baseRunway, 4.25f);
Advance(upgradedRunway, 4.25f);
Check(upgradedRunway.Data.runwayAvailableAt < baseRunway.Data.runwayAvailableAt, "runway upgrade reduces actual separation time");
Console.WriteLine("PASS exclusive facility rewards change real holding and runway capacity");

static float SecondArrivalInterval(AirportModel airport, float until)
{
    int oldId = airport.Data.nextId;
    float first = -1;
    int ticks = (int)Math.Round((until - airport.Data.time) / Step);
    for (int i = 0; i < ticks; i++)
    {
        airport.Tick();
        if (airport.Data.nextId == oldId) continue;
        oldId = airport.Data.nextId;
        if (first >= 0) return airport.Data.time - first;
        first = airport.Data.time;
    }
    throw new InvalidOperationException("Expected a pair of arrivals");
}
var openingAirport = new AirportModel(3);
var rushAirport = new AirportModel(3);
rushAirport.Data.time = 234;
rushAirport.Data.stage = AirportStage.Regional;
rushAirport.Data.nextWaveAt = 235;
rushAirport.Data.nextSpawn = 240;
Check(SecondArrivalInterval(openingAirport, 90) > 25 && SecondArrivalInterval(rushAirport, 250) < 8,
    "opening is spaced out, later arrivals can form a rush");
Console.WriteLine("PASS phased demand and reproducible arrival waves");

static AirportModel Conflict()
{
    var airport = new AirportModel(41);
    airport.Data.nextSpawn = 1000;
    var west = airport.FindFlight(1);
    var east = airport.Spawn(false, true);
    Check(airport.Assign(west.id, 1) && airport.Assign(east.id, 2), "two arrivals assigned");
    west.node = Node(13, 7);
    west.state = FlightState.TaxiIn;
    west.route = new List<int> {Node(12, 7), Node(11, 7), Node(10, 7), Node(9, 7), Node(9, 6), Node(9, 5)};
    east.node = Node(12, 7);
    east.state = FlightState.TaxiIn;
    east.route = new List<int> {Node(13, 7), Node(14, 7), Node(15, 7), Node(15, 6), Node(15, 5)};
    return new AirportModel(airport.Data);
}
var deadlocked = Conflict();
var bypassed = Conflict();
Advance(deadlocked, 8);
Advance(bypassed, 8);
foreach (var (a, b) in new[] {(Node(12,7),Node(12,8)),(Node(12,8),Node(15,8)),(Node(15,8),Node(15,7))})
{
    Check(bypassed.BuildTaxiway(plan, bypassed.Plan(a, b, plan)), "build bypass");
    for (int i = 1; i < plan.Count; i++)
        Check(bypassed.EditTaxiway(EdgeKey(plan[i - 1], plan[i]), 1), "set one-way bypass");
}
Advance(deadlocked, 70, () => Dispatch(deadlocked));
Advance(bypassed, 70, () => Dispatch(bypassed));
Check(deadlocked.Data.flightsHandled == 0 && bypassed.Data.flightsHandled == 2 &&
    deadlocked.Data.gates.Count == bypassed.Data.gates.Count, "one-way bypass improves throughput without adding stands");
Console.WriteLine("PASS one-way bypass throughput at equal gate count: 0 → 2 flights");

var directRoute = new AirportModel(7);
var detourRoute = new AirportModel(7);
foreach (var airport in new[] {directRoute, detourRoute}) airport.Data.nextSpawn = 1000;
foreach (var (a, b) in new[] {(Node(20,7), Node(20,3)), (Node(20,3), Node(13,3)), (Node(13,3), Node(13,7))})
    Check(detourRoute.BuildTaxiway(plan, detourRoute.Plan(a, b, plan)), "build long detour");
Check(detourRoute.EditTaxiway(EdgeKey(Node(16,7), Node(17,7)), 1), "force inbound traffic onto the detour");
foreach (var airport in new[] {directRoute, detourRoute})
{
    Check(airport.Assign(airport.Spawn(true, true).id, 2), "same aircraft and same gate");
    Advance(airport, 77);
    Check(airport.FindFlight(2).state == FlightState.Ready, "both routes complete safely");
}
Check(detourRoute.FindFlight(2).taxiSeconds > directRoute.FindFlight(2).taxiSeconds + 8,
    "longer routing consumes more time before the gate can turn around");
Console.WriteLine($"PASS longer route ties up a stand for {detourRoute.FindFlight(2).taxiSeconds - directRoute.FindFlight(2).taxiSeconds:0.0}s longer");

var oldAirport = new AirportModel(12);
oldAirport.FindFlight(1).fuel = HoldingSeconds;
var oldSave = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(oldAirport.Data, options)).AsObject();
foreach (string field in new[] {"automatic", "gatePolicy", "holdingUpgrades", "runwayUpgrades", "serviceUpgrades",
    "waveRemaining", "nextWaveAt", "gateStress", "runwayStress", "taxiStress", "holdingStress", "runwayPressure"})
    oldSave.Remove(field);
oldSave["flights"][0].AsObject().Remove("holdingLimit");
oldSave["flights"][0].AsObject().Remove("taxiSeconds");
var oldData = oldSave.Deserialize<AirportData>(options);
Check(IsValidSave(oldData), "prior format-1 saves still load");
var oldRestored = new AirportModel(oldData);
Check(oldRestored.HoldingCapacity == 3 && !oldRestored.Data.automatic, "old sessions get safe strategy defaults");
Advance(oldRestored, 90, () => Dispatch(oldRestored));
Check(oldRestored.Data.flightsHandled > 0, "old sessions can complete a flight");
Console.WriteLine("PASS prior save-schema compatibility");

Check(CanTransition(FlightState.Landing, FlightState.RunwayExit) &&
    !CanTransition(FlightState.Landing, FlightState.Servicing) &&
    !CanTransition(FlightState.Ready, FlightState.Departed) &&
    !CanTransition(FlightState.Departed, FlightState.TakingOff), "invalid state transitions are not legal");
var diversion = new AirportModel(17);
var diverted = diversion.FindFlight(1);
Check(diversion.Assign(1, 1) && !diversion.Assign(1, 2) && !diversion.Depart(1), "duplicate or premature clearance rejected");
diversion.Data.runwayAvailableAt = 1000;
diverted.fuel = .01f;
diversion.Tick();
Check(diverted.state == FlightState.Diverted && diversion.FindFlight(1) == null &&
    diversion.FindGate(1).owner == 0 && diversion.Data.diversions == 1, "diversion frees the reserved stand once");
Advance(diversion, 1);
Check(diversion.Data.diversions == 1 && diversion.Data.flightsHandled == 0, "terminal flight cannot score or divert again");
Console.WriteLine("PASS explicit state transitions, rejected clearance and terminal outcomes");

var rollout = RunwayScenario(RunwayPolicy.Arrivals);
rollout.Tick();
var landing = rollout.FindFlight(2);
Check(landing.state == FlightState.Landing && landing.bufferNodePlusOne == Node(20,8) + 1 && rollout.RunwayOccupied,
    "medium aircraft holds an extra clear exit node before landing");
Check(!rollout.EditTaxiway(EdgeKey(Exit, Node(20,9)), -1) &&
    !rollout.EditTaxiway(EdgeKey(Node(20,9), Node(20,8)), -1), "cannot remove either reserved rollout segment");
while (landing.state == FlightState.Landing) rollout.Tick();
Check(landing.state == FlightState.RunwayExit && rollout.RunwayOccupied &&
    rollout.FindFlight(1).state == FlightState.TakeoffQueued, "runway still occupied after touchdown");
var rolloutData = JsonSerializer.Deserialize<AirportData>(JsonSerializer.Serialize(rollout.Data, options), options);
Check(IsValidSave(rolloutData), "runway exit reservations persist");
var resumedRollout = new AirportModel(rolloutData);
Advance(resumedRollout, .55f);
Check(resumedRollout.RunwayOccupied && resumedRollout.FindFlight(2).bufferNodePlusOne != 0,
    "saved aircraft keeps both reservations while moving off the runway");
Advance(resumedRollout, .8f);
Check(!resumedRollout.RunwayOccupied && resumedRollout.FindFlight(2).state == FlightState.TaxiIn &&
    resumedRollout.FindFlight(2).bufferNodePlusOne == 0, "clear the runway and promote the extra reservation");
Console.WriteLine("PASS atomic medium rollout reservation, exclusive runway and mid-exit restore");

var blockedRollout = RunwayScenario(RunwayPolicy.Arrivals);
var crossing = blockedRollout.Spawn(false, true);
Check(blockedRollout.Assign(crossing.id, 1), "crossing aircraft has a destination");
crossing.state = FlightState.TaxiIn;
crossing.node = Node(20,8);
crossing.route.Clear();
blockedRollout = new AirportModel(blockedRollout.Data);
blockedRollout.Tick();
Check(blockedRollout.FindFlight(2).state == FlightState.LandingQueued &&
    blockedRollout.FindFlight(1).state == FlightState.TakingOff,
    "even arrivals-first cannot land a medium flight into occupied safety space");
Console.WriteLine("PASS occupied exit buffer blocks only unsafe runway assignments");

var emergencyPolicy = RunwayScenario(RunwayPolicy.Emergency, 22);
var balancedPolicy = RunwayScenario(RunwayPolicy.Balanced, 22);
emergencyPolicy.FindFlight(1).age = balancedPolicy.FindFlight(1).age = 20;
emergencyPolicy.Tick();
balancedPolicy.Tick();
Check(emergencyPolicy.FindFlight(2).state == FlightState.Landing &&
    balancedPolicy.FindFlight(1).state == FlightState.TakingOff, "emergency policy moves a fuel-limited arrival ahead");
var oldDeparture = RunwayScenario(RunwayPolicy.Emergency, 22);
oldDeparture.FindFlight(1).age = 50;
oldDeparture.Tick();
Check(oldDeparture.FindFlight(1).state == FlightState.TakingOff, "queue aging protects a long-waiting departure");
Console.WriteLine("PASS emergency runway policy and starvation protection");

static AirportModel FollowingFixture(bool medium)
{
    var airport = new AirportModel(3);
    airport.Data.nextSpawn = 1000;
    var leader = airport.FindFlight(1);
    var follower = airport.Spawn(medium, true);
    Check(airport.Assign(leader.id, 1) && airport.Assign(follower.id, 2), "both have gates");
    leader.state = FlightState.Waiting;
    leader.node = Node(12,7);
    leader.route.Clear();
    leader.replanAt = 100;
    follower.state = FlightState.TaxiIn;
    follower.node = Node(10,7);
    follower.route = new List<int> {Node(11,7), Node(12,7), Node(13,7), Node(14,7), Node(15,7), Node(15,6), Node(15,5)};
    return new AirportModel(airport.Data);
}
var lightFollowing = FollowingFixture(false);
var mediumFollowing = FollowingFixture(true);
lightFollowing.Tick();
mediumFollowing.Tick();
Check(lightFollowing.FindFlight(2).next == Node(11,7) &&
    mediumFollowing.FindFlight(2).state == FlightState.Waiting && mediumFollowing.FindFlight(2).next < 0,
    "medium follower keeps an additional gap behind a stationary leader");
int routeSearches = mediumFollowing.RouteSearches;
Advance(mediumFollowing, 3.9f);
Check(mediumFollowing.RouteSearches - routeSearches <= 5, "blocked aircraft replan with backoff, not every tick");
Console.WriteLine("PASS size-dependent following gap and bounded replanning");

var editable = new AirportModel(99);
var incoming = editable.Spawn(true, true);
Check(editable.Assign(incoming.id, 2), "reserve medium stand and original route");
int editedLeg = EdgeKey(Node(20,7), Node(19,7));
Check(!editable.EditTaxiway(editedLeg, -1), "without a bypass, deletion would isolate the arrival");
foreach (var (a, b) in new[] {(Node(20,8), Node(15,8)), (Node(15,8), Node(15,7))})
    Check(editable.BuildTaxiway(plan, editable.Plan(a, b, plan)), "create a safe alternate route");
Check(editable.EditTaxiway(editedLeg, -1) && incoming.route.Contains(Node(15,8)) &&
    editable.FindTaxiway(editedLeg) == null && IsValidSave(editable.Data), "successful edit commits the alternate route atomically");
Console.WriteLine("PASS topology preflight permits rerouting and rejects isolation");

var measurements = new TrafficComparison();
measurements.Begin(new TrafficReading(10, 3, 60, 7, 12, 2));
measurements.Observe(new TrafficReading(69, 4, 80, 8, 17, 13));
Check(measurements.Measuring && !measurements.Baseline.HasValue, "sample waits a full simulated minute");
measurements.Observe(new TrafficReading(70, 5, 90, 10, 19, 15));
measurements.Begin(new TrafficReading(85, 6, 100, 11, 20, 16));
measurements.Observe(new TrafficReading(145, 10, 160, 16, 23, 31));
Check(measurements.Baseline.Value.Flights == 2 && measurements.Comparison.Value.Flights == 4 &&
    measurements.Comparison.Value.BlockedSeconds == 3, "equal windows report interval deltas rather than lifetime totals");
Console.WriteLine("PASS before/after measurements use equal simulation-time windows");

var steady = new AirportModel(51);
steady.Data.nextSpawn = 1000;
Check(steady.Assign(1, 1), "assign an uncongested flight");
int initialSearches = steady.RouteSearches;
Advance(steady, 45);
Check(steady.FindFlight(1).state == FlightState.Ready &&
    steady.RouteSearches == initialSearches && steady.GroundLegs > 10, "steady taxi movement does not request new routes");
Console.WriteLine($"PASS uncongested taxi path reused for {steady.GroundLegs} consecutive legs");

static TrafficReading CaptureMinute(AirportModel airport, TrafficComparison study)
{
    study.Begin(airport.ReadTraffic());
    for (int i = 0; i < 1250 && study.Measuring; i++)
    {
        Dispatch(airport);
        airport.Tick();
        study.Observe(airport.ReadTraffic());
    }
    Check(!study.Measuring, "controlled sample reached 60 simulation seconds");
    return study.Comparison ?? study.Baseline.Value;
}
var measuredBefore = Conflict();
var measuredAfter = Conflict();
Advance(measuredBefore, 8);
Advance(measuredAfter, 8);
foreach (var (a, b) in new[] {(Node(12,7), Node(12,8)), (Node(12,8), Node(15,8)), (Node(15,8), Node(15,7))})
{
    Check(measuredAfter.BuildTaxiway(plan, measuredAfter.Plan(a, b, plan)), "build measured bypass");
    for (int i = 1; i < plan.Count; i++)
        Check(measuredAfter.EditTaxiway(EdgeKey(plan[i-1], plan[i]), 1), "make measured bypass one way");
}
var liveStudy = new TrafficComparison();
var beforeReading = CaptureMinute(measuredBefore, liveStudy);
var afterReading = CaptureMinute(measuredAfter, liveStudy);
Check(beforeReading.Flights == 0 && afterReading.Flights == 2 &&
    beforeReading.BlockedSeconds > afterReading.BlockedSeconds && afterReading.Legs > 0,
    "same demand and stands, more flights and less waiting after a bypass");
Console.WriteLine($"PASS real 60s comparison: {beforeReading.Flights} → {afterReading.Flights} flights, {beforeReading.BlockedSeconds:0.0} → {afterReading.BlockedSeconds:0.0} aircraft-seconds waiting");

var interruptedExit = RunwayScenario(RunwayPolicy.Arrivals);
interruptedExit.Tick();
var rolling = interruptedExit.FindFlight(2);
while (rolling.state == FlightState.Landing) interruptedExit.Tick();
var blocker = interruptedExit.Spawn(false, true);
Check(interruptedExit.Assign(blocker.id, 1), "new traffic crosses beyond the already reserved exit");
blocker.state = FlightState.Waiting;
blocker.node = Node(20,7);
blocker.route.Clear();
blocker.replanAt = 1000;
interruptedExit = new AirportModel(interruptedExit.Data);
Advance(interruptedExit, 1.25f);
Check(rolling.state == FlightState.Waiting && rolling.node == Node(20,9) && rolling.next == -1 &&
    rolling.bufferNodePlusOne == 0 && !interruptedExit.RunwayOccupied, "release an unused exit reservation without moving the aircraft into the blockage");
Console.WriteLine("PASS unused exit reservation releases safely when downstream clearance is lost");

var ownership = new TouchOwnership();
ownership.Begin(1, true);
ownership.Begin(2, false);
Check(!ownership.CanPinch(1, 2), "a touch that started on UI cannot turn into a map pinch");
ownership.End(1);
ownership.Begin(3, false);
Check(ownership.CanPinch(2, 3), "two map touches can pinch");
ownership.Suppress();
Check(!ownership.CanPinch(2, 3), "interruption and rotation suppress an ongoing gesture");
ownership.Reset();
ownership.Begin(4, false);
ownership.Begin(5, false);
Check(ownership.CanPinch(4, 5), "fresh contacts work after cancellation");
Console.WriteLine("PASS touch ownership and gesture suppression");

var activity = new AppActivity();
Check(activity.SetFocused(false) && !activity.Active, "loss of focus triggers suspension");
Check(!activity.SetPaused(true), "duplicate interruption callback does not suspend twice");
Check(!activity.SetFocused(true) && !activity.Active, "must wait for both resume callbacks");
Check(!activity.SetPaused(false) && activity.Active, "resume does not itself start a new suspension");
Check(activity.SetPaused(true) && !activity.SetFocused(false), "callback order remains safe");
Check(activity.AtHome && !activity.HasRun, "the startup menu has no active run to resume");
activity.MarkRunStarted();
activity.OpenOperation();
Check(!activity.AtHome && activity.SetFocused(true) == false && activity.SetPaused(false) == false,
    "only the navigation action switches to operations");
Check(activity.SetPaused(true) && !activity.AtHome, "switching apps does not reset the visible screen");
Check(!activity.SetPaused(false) && activity.Active && !activity.AtHome,
    "warm resume returns to the same airport");
var coldLaunch = new AppActivity();
Check(coldLaunch.Active && coldLaunch.AtHome && !coldLaunch.HasRun,
    "a fresh process cannot resume a run from a previous process");
coldLaunch.OpenOperation();
coldLaunch.ShowHome();
Check(!coldLaunch.HasRun, "a mission does not create an endless run to resume");
activity.ShowHome();
Check(activity.AtHome && activity.HasRun, "return to the menu offers resume during the same process");
Console.WriteLine("PASS lifecycle callbacks, cold launch menu, and warm operation resume");

string journalDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airport-journal-" + Guid.NewGuid());
try
{
    var index = new SessionJournal(journalDirectory);
    var saved = new AirportModel(382);
    Check(saved.Assign(1, 1), "checkpoint with a gate assigned");
    saved.Tick();
    string early = JsonSerializer.Serialize(saved.Data, options);
    Check(index.Store(early), "first checkpoint writes");
    Advance(saved, 1);
    string latest = JsonSerializer.Serialize(saved.Data, options);
    Check(index.Store(latest), "second checkpoint writes");
    bool Usable(string content)
    {
        try { return IsValidSave(JsonSerializer.Deserialize<AirportData>(content, options)); }
        catch (JsonException) { return false; }
    }
    var loaded = new SessionJournal(journalDirectory);
    Check(loaded.Load(Usable) == latest, "newest valid checkpoint wins");
    System.IO.File.WriteAllText(System.IO.Path.Combine(journalDirectory, "session-0.json.tmp"), "3\n{");
    Check(new SessionJournal(journalDirectory).Load(Usable) == latest, "incomplete temporary write is ignored");
    System.IO.File.WriteAllText(System.IO.Path.Combine(journalDirectory, "session-1.json"), "2\n{");
    var fallback = new SessionJournal(journalDirectory);
    Check(fallback.Load(Usable) == early, "corrupt newest checkpoint falls back without losing reservation");
    Check(fallback.Store(latest) && new SessionJournal(journalDirectory).Load(Usable) == latest, "checkpoint can be written again after fallback");
}
finally
{
    if (System.IO.Directory.Exists(journalDirectory)) System.IO.Directory.Delete(journalDirectory, true);
}
Console.WriteLine("PASS rotating checkpoints, corrupt-save fallback and interrupted file writes");

var gatePreview = new AirportModel(221);
var spur = new List<int>();
int spurCost = gatePreview.Plan(Node(11,7), Node(11,5), spur);
Check(gatePreview.BuildTaxiway(spur, spurCost), "connect a gate endpoint");
int gateBudget = gatePreview.Data.budget;
Check(gatePreview.CanBuildGate(Node(11,5), false) && gatePreview.Data.gates.Count == 2 &&
    gatePreview.Data.budget == gateBudget, "preview leaves airport and resources unchanged");
Check(gatePreview.BuildGate(Node(11,5), false) && !gatePreview.CanBuildGate(Node(11,5), false),
    "commit revalidates and can charge only once");
Console.WriteLine("PASS read-only gate preview and single confirmed construction");

model = new AirportModel(5);
model.Data.nextSpawn = 1000;
var localGoal = model.NextStageGoal.Value;
Check(localGoal.Number == 2 && localGoal.Tier == AirportStage.Regional && localGoal.Completed == 0 &&
    localGoal.Required == 3 && localGoal.Rating == 72 && localGoal.Gates == 2, "first stage objective mirrors the promotion rules");
model.Data.score = 10000;
Advance(model, 120);
Check(model.StageIndex == 0 && model.Data.flights.TrueForAll(flight => !flight.medium),
    "score and time do not advance the airport without completed flights");
model.Data.flightsHandled = 3;
model.Data.rating = 68;
model.Tick();
Check(model.StageIndex == 0, "poor operations delay regional progression");
model.Data.rating = 95;
model.Tick();
Check(model.StageIndex == 1 && model.Growth == AirportStage.Regional, "healthy completed flights open regional traffic");
float regionalInterval = model.StageFlightInterval;
model.Data.flightsHandled = 7;
model.Tick();
Check(model.StageIndex == 2 && model.StageFlightInterval < regionalInterval &&
    model.NextStageGoal.Value.Required == 6, "second regional stage adds demand and a new objective");
model.Data.flightsHandled = 13;
model.Tick();
Check(model.StageIndex == 2, "international still needs apron capacity");
int growthCost = model.Plan(Node(11,7), Node(11,5), plan);
Check(model.BuildTaxiway(plan, growthCost) && model.BuildGate(Node(11,5), true), "expand the apron");
model.Tick();
Check(model.StageIndex == 3 && model.Growth == AirportStage.International, "connected third stand unlocks international operations");
model.Data.flightsHandled = 18;
model.Tick();
Check(model.StageIndex == 4, "international traffic advances to stage five");
model.Data.flightsHandled = 23;
model.Tick();
Check(model.StageIndex == 5, "international traffic advances to stage six");
model.Data.flightsHandled = 27;
model.Tick();
Check(model.StageIndex == 5, "hub requires an additional connected stand");
int extraCost = model.Plan(Node(17,7), Node(17,5), plan);
Check(model.BuildTaxiway(plan, extraCost) && model.BuildGate(Node(17,5), false), "add fourth stand");
model.Tick();
Check(model.StageIndex == 6 && model.Growth == AirportStage.Hub, "the original hub save begins with stage seven");
foreach (var (flights, index) in new[] {(34, 7), (42, 8), (51, 9), (61, 10)})
{
    float previousInterval = model.StageFlightInterval;
    model.Data.flightsHandled = flights - 1;
    model.Tick();
    Check(model.StageIndex == index - 1, "a stage cannot clear a flight early");
    model.Data.flightsHandled++;
    model.Tick();
    Check(model.StageIndex == index && model.StageFlightInterval <= previousInterval, "each hub objective increases or sustains demand");
}
Check(!model.NextStageGoal.HasValue && !model.Ended, "the tenth clear opens endless operations");

AirportModel RestoreStage()
{
    return new AirportModel(JsonSerializer.Deserialize<AirportData>(
        JsonSerializer.Serialize(model.Data, contentOptions), contentOptions));
}
var restoredHub = RestoreStage();
Check(restoredHub.StageIndex == AirportModel.StageCount && restoredHub.Data.flightsHandled == 61 &&
    !restoredHub.NextStageGoal.HasValue, "existing save format preserves all completed stages");
model.Data.flightsHandled = 37;
var previousHubSave = RestoreStage();
Check(previousHubSave.StageIndex == 7 && previousHubSave.NextStageGoal.Value.Completed == 3 &&
    previousHubSave.NextStageGoal.Value.Required == 8 &&
    previousHubSave.Data.gates.Count == 4, "an old hub save keeps its airport and earns credit for prior flights");
Console.WriteLine("PASS all ten stage clears, rising demand, capacity gates, and old saves");

var facilities = new AirportModel(55);
facilities.Data.budget = 200;
facilities.Data.nextSpawn = 10000;
Check(!facilities.BuildFacility(AirportFacility.TerminalB) &&
    !facilities.BuildFacility(AirportFacility.DepartureRunway), "infrastructure is locked in early stages");
facilities.Data.stage = AirportStage.International;
facilities.Data.flightsHandled = 13;
Check(facilities.BuildFacility(AirportFacility.TerminalB) && facilities.TerminalCount == 2 &&
    facilities.GateLabel(facilities.FindGate(1)) == "B1" && facilities.GateLabel(facilities.FindGate(2)) == "A2",
    "opening the west terminal assigns only west gates");
Check(!facilities.BuildFacility(AirportFacility.TerminalB) &&
    !facilities.BuildFacility(AirportFacility.TerminalC) && facilities.Data.budget == 186,
    "facility costs are charged once and stage limits apply");
Check(facilities.Assign(1, 1), "flight assigned to terminal B");
while (facilities.FindFlight(1).state != FlightState.Ready && facilities.Data.time < 100)
    Advance(facilities, 1);
var westFlight = facilities.FindFlight(1);
Check(westFlight.state == FlightState.Ready && Math.Abs(facilities.ServiceDuration(westFlight) - westFlight.Service * .85f) < .001f,
    "west terminal shortens new services at its own gates");
facilities.Data.stage = AirportStage.Hub;
facilities.Data.flightsHandled = 27;
Check(facilities.BuildFacility(AirportFacility.TerminalC) && facilities.GateLabel(facilities.FindGate(2)) == "C2" &&
    !facilities.BuildFacility(AirportFacility.DepartureRunway), "stage seven opens the east terminal first");
facilities.Data.flightsHandled = 34;
Check(facilities.BuildFacility(AirportFacility.DepartureRunway) && facilities.Data.budget == 142 &&
    !facilities.AuxiliaryRunwayLinked && !facilities.Depart(1, true), "27L needs a connected taxi route");
int auxCost = facilities.Plan(Node(X(AuxEntry),7), AuxEntry, plan);
Check(auxCost > 0 && facilities.BuildTaxiway(plan, auxCost) && facilities.AuxiliaryRunwayLinked &&
    facilities.CanUseAuxiliaryRunway(westFlight.node) && facilities.Depart(1, true), "connect and use the new runway");
var automaticChoiceData = JsonSerializer.Deserialize<AirportData>(
    JsonSerializer.Serialize(facilities.Data, contentOptions), contentOptions);
var automaticChoiceFlight = automaticChoiceData.flights.Single(flight => flight.id == westFlight.id);
automaticChoiceFlight.auxiliaryDeparture = automaticChoiceFlight.outbound = false;
automaticChoiceFlight.state = FlightState.Ready;
automaticChoiceFlight.route.Clear();
automaticChoiceData.runwayAvailableAt = automaticChoiceData.time + 50;
var automaticChoice = new AirportModel(automaticChoiceData);
Check(automaticChoice.Depart(westFlight.id) && automaticChoiceFlight.auxiliaryDeparture &&
    IsValidSave(automaticChoice.Data), "automatic routing can pick the secondary runway when the main queue is delayed");
Check(!facilities.EditTaxiway(EdgeKey(AuxEntry, Node(X(AuxEntry), 2)), -1), "construction cannot strand a clearance already using 27L");
while (westFlight.state != FlightState.TakingOff && facilities.Data.time < 160)
    Advance(facilities, .1f);
Check(facilities.RunwayFlight(true) == westFlight, "departing aircraft occupies 27L");
var concurrentArrival = facilities.Spawn(true, true);
Check(facilities.Assign(concurrentArrival.id, 2), "assign arrival while auxiliary runway is active");
Advance(facilities, .1f);
Check(facilities.RunwayFlight(false) == concurrentArrival && concurrentArrival.state == FlightState.Landing &&
    facilities.RunwayFlight(true) == westFlight, "independent runways support simultaneous takeoff and landing");

string simultaneous = JsonSerializer.Serialize(facilities.Data, contentOptions);
var restoredFacilities = new AirportModel(JsonSerializer.Deserialize<AirportData>(simultaneous, contentOptions));
Check(restoredFacilities.RunwayFlight(false)?.id == concurrentArrival.id && restoredFacilities.RunwayFlight(true)?.id == westFlight.id &&
    restoredFacilities.TerminalCount == 3 && restoredFacilities.AuxiliaryRunwayLinked,
    "save restores both runway reservations and terminals");
Advance(restoredFacilities, 5f);
Check(restoredFacilities.RunwayFlight(true) == null && restoredFacilities.RunwayFlight(false)?.id == concurrentArrival.id &&
    restoredFacilities.Data.flightsHandled == 35, "releasing 27L cannot release the primary runway or count twice");
var invalidFacilities = JsonSerializer.Deserialize<AirportData>(simultaneous, contentOptions);
invalidFacilities.flights.Single(flight => flight.id == westFlight.id).auxiliaryDeparture = false;
Check(!IsValidSave(invalidFacilities), "restoration rejects two occupants on the primary runway");
invalidFacilities = JsonSerializer.Deserialize<AirportData>(simultaneous, contentOptions);
invalidFacilities.auxiliaryRunway = false;
Check(!IsValidSave(invalidFacilities), "restoration rejects a flight or taxiway assigned to an unbuilt runway");
Console.WriteLine("PASS terminals, facility costs, and simultaneous independent runways with save restoration");

foreach (AirportSite site in Enum.GetValues(typeof(AirportSite)))
{
    var upgraded = new AirportModel(4, site);
    upgraded.Data.stage = AirportStage.Hub;
    upgraded.Data.flightsHandled = 34;
    upgraded.Data.budget = 100;
    Check(upgraded.BuildFacility(AirportFacility.DepartureRunway), "late runway opens on " + site);
    int costToRunway = upgraded.Plan(Node(X(AuxEntry), 7), AuxEntry, plan);
    Check(costToRunway > 0 && upgraded.BuildTaxiway(plan, costToRunway) && upgraded.AuxiliaryRunwayLinked &&
        IsValidSave(upgraded.Data), "each site can link and restore its later departure runway: " + site);
}
Console.WriteLine("PASS late runway access on named and legacy airfields");

foreach (AirportSite site in Enum.GetValues(typeof(AirportSite)))
{
    var variant = new AirportModel(42, site);
    Check(IsValidSave(variant.Data) && variant.Data.gates.TrueForAll(gate => variant.GateConnected(gate)), "site starts with two connected gates: " + site);
    Advance(variant, 155, () => Dispatch(variant));
    Check(variant.Data.flightsHandled >= 3 && variant.Data.diversions == 0, "opening is playable: " + site);
}
var flat = new AirportModel(1);
var island = new AirportModel(1, AirportSite.Island);
var mountain = new AirportModel(1, AirportSite.Mountain);
var city = new AirportModel(1, AirportSite.City);
var desert = new AirportModel(1, AirportSite.Desert);
Check(flat.Plan(Node(6,7),Node(6,5),plan) > 0 && island.Plan(Node(6,7),Node(6,5),plan) < 0,
    "shoreline changes apron expansion");
Check(!mountain.BuildableTerrain(Node(13,4)) && !city.BuildableTerrain(Node(12,4)) &&
    desert.FindGate(1).node != flat.FindGate(1).node, "ridge, town boundaries and desert taxi distances differ");
Console.WriteLine("PASS fifteen site variants start safely and terrain alters construction");

Check(WorldAirports.Selectable.Length == 9, "nine named airports are directly selectable");
var namedStarts = new HashSet<string>();
foreach (var site in WorldAirports.Selectable)
{
    var profile = WorldAirports.Profile(site);
    var airport = new AirportModel(44, site);
    string signature = string.Join(",", airport.Data.gates.Select(gate => gate.node)) + ":" +
        string.Join(",", airport.Data.taxiways.Select(edge => edge.Key).OrderBy(key => key));
    Check(namedStarts.Add(signature) && WorldAirports.Field(site) == "Field" + profile.Code,
        "each world airport has its own initial layout and field art");
    Advance(airport, 120, () => Dispatch(airport));
    var restoredWorldAirport = new AirportModel(JsonSerializer.Deserialize<AirportData>(
        JsonSerializer.Serialize(airport.Data, contentOptions), contentOptions));
    Check(IsValidSave(restoredWorldAirport.Data) && restoredWorldAirport.Data.site == site &&
        restoredWorldAirport.Data.flightsHandled == airport.Data.flightsHandled, "named airport restores its original layout and progress");
}
Check((int)AirportSite.City == 3 && (int)AirportSite.Desert == 5 &&
    WorldAirports.Field(AirportSite.City) == "Field", "legacy map IDs and art remain compatible");
Check(new AirportModel(44, AirportSite.Incheon).BuildableTerrain(Node(6, 5)) &&
    !new AirportModel(44, AirportSite.Kansai).BuildableTerrain(Node(6, 5)) &&
    !new AirportModel(44, AirportSite.Schiphol).BuildableTerrain(Node(13, 4)) &&
    !new AirportModel(44, AirportSite.Heathrow).BuildableTerrain(Node(11, 5)),
    "airport-specific boundaries constrain construction in different places");
Console.WriteLine("PASS nine distinct world layouts, named save restoration, and legacy identifiers");

var heavyAirport = new AirportModel(72);
heavyAirport.Data.nextSpawn = 1000;
int heavyCost = heavyAirport.Plan(Node(11,7), Node(11,5), plan);
Check(heavyAirport.BuildTaxiway(plan, heavyCost), "new stand connection");
Check(!heavyAirport.CanBuildGate(Node(11,5), true, true), "large gate is a progression unlock");
heavyAirport.Data.stage = AirportStage.International;
Check(heavyAirport.BuildGate(Node(11,5), true, true), "build heavy stand");
var wide = heavyAirport.Spawn(false, true, large: true);
Check(!heavyAirport.Assign(wide.id, 2) && heavyAirport.Assign(wide.id, 3), "heavy aircraft requires a large stand");
Advance(heavyAirport, 80);
Check(wide.state == FlightState.Ready && heavyAirport.Depart(wide.id), "heavy aircraft can complete service and depart");
Advance(heavyAirport, 27);
Check(heavyAirport.FindFlight(wide.id) == null && heavyAirport.Data.passengers == 240 && heavyAirport.Data.score >= 280,
    "heavy aircraft delivers its own capacity and reward");
Console.WriteLine("PASS playable large aircraft and stand compatibility");

var warned = new AirportModel(142);
warned.Data.stage = AirportStage.Regional;
warned.Data.time = 145;
warned.Data.nextSpawn = 999;
warned.Tick();
Check(warned.Data.airportEvent == AirportEvent.Rain && !warned.EventActive &&
    warned.Data.eventAt - warned.Data.time >= 27.99f, "weather warning before effects");
float normalSpacing = warned.RunwaySeparation;
Advance(warned, 23);
Check(warned.RunwaySeparation == normalSpacing, "no slowdown during forecast");
Advance(warned, 6);
Check(warned.EventActive && warned.RunwaySeparation > normalSpacing, "weather changes runway spacing");
var delayed = new AirportModel(27);
delayed.Data.nextSpawn = 999;
delayed.Data.airportEvent = AirportEvent.Inspection;
delayed.Data.eventAt = .1f;
delayed.FindFlight(1).fuel = 9;
Advance(delayed, 1);
Check(!delayed.EventActive && delayed.Data.airportEvent == AirportEvent.None, "inspection cancelled rather than trapping urgent traffic");
var inspection = RunwayScenario(RunwayPolicy.Arrivals);
inspection.Data.airportEvent = AirportEvent.Inspection;
inspection.Data.eventAt = .04f;
inspection.Tick();
Check(inspection.EventActive && !inspection.RunwayOccupied, "scheduled inspection temporarily holds runway clearance");
Advance(inspection, 6);
Check(!inspection.EventActive && inspection.RunwayOccupied, "runway returns to service after inspection");
Console.WriteLine("PASS event warning and harmless deferral, bounded inspection and weather effects");

var serviceIncident = new AirportModel(22);
serviceIncident.Data.nextSpawn = 999;
Check(serviceIncident.Assign(1, 1), "arrange a real gate arrival");
for (int i = 0; i < 600 && serviceIncident.FindFlight(1).state != FlightState.AtGate; i++) serviceIncident.Tick();
Check(serviceIncident.FindFlight(1).state == FlightState.AtGate, "arrived at gate");
serviceIncident.Data.airportEvent = AirportEvent.ServiceDelay;
serviceIncident.Data.eventApplied = true;
serviceIncident.Data.eventAt = serviceIncident.Data.time;
Advance(serviceIncident, 1);
Check(serviceIncident.ServiceDuration(serviceIncident.FindFlight(1)) > serviceIncident.FindFlight(1).Service,
    "service delay is applied when the ground service starts");

var burst = new AirportModel(51);
burst.Data.airportEvent = AirportEvent.DemandSurge;
burst.Data.eventAt = .03f;
burst.Data.nextSpawn = 999;
burst.Tick();
Check(burst.EventActive && burst.Data.flights.Count == 2 && burst.Data.waveRemaining == 1,
    "a safe demand surge queues short-spaced arrivals");
var priority = new AirportModel(51);
priority.Data.airportEvent = AirportEvent.PriorityArrival;
priority.Data.eventAt = .03f;
priority.Data.nextSpawn = 999;
priority.Tick();
Check(priority.Data.flights.Exists(flight => flight.priorityRequest && flight.fuel > HoldingSeconds),
    "priority request spawns with enough fuel to respond");
Console.WriteLine("PASS ground-service delay, controlled demand surge and nonpunitive priority arrival");

var cueBudget = new AirportCueBudget();
Check(cueBudget.Acquire(AirportCue.Approach, 0, 5) == 0, "first cue occupies a voice");
Check(cueBudget.Acquire(AirportCue.Gate, .04f, 5) == -1, "global gap survives fast-forward");
Check(cueBudget.Acquire(AirportCue.Approach, .3f, 5) == -1, "approach cues are rate-limited");
Check(cueBudget.Acquire(AirportCue.Gate, .4f, 5) == 1 &&
    cueBudget.Acquire(AirportCue.Clearance, .6f, 5) == 2 &&
    cueBudget.Acquire(AirportCue.Service, .8f, 5) == 3, "at most four occupied voices");
Check(cueBudget.Acquire(AirportCue.Touchdown, 1, 5) == -1, "background cue cannot evict a voice");
Check(cueBudget.Acquire(AirportCue.Record, 1.1f, 2) == 0, "record can replace the lowest-priority voice");
cueBudget.Reset();
Check(cueBudget.Acquire(AirportCue.Approach, 2, 5) == 0, "reset on suspension clears old voices");
Console.WriteLine("PASS real-time cue rate limit, four simultaneous voices and priority replacement");

var mood = new TrafficMood();
Check(mood.Observe(1f, 1f, true) == TrafficMoodChange.None && mood.Tension > 0 && mood.Tension < 1,
    "pressure rises gradually without announcing a brief queue");
Check(mood.Observe(1f, 1f, true) == TrafficMoodChange.Busy, "a sustained queue produces one alert");
Check(mood.Observe(1f, 1f, true) == TrafficMoodChange.None, "same queue does not repeat its warning");
Check(mood.Observe(5f, 0f, false) == TrafficMoodChange.None && mood.Busy, "pause does not count as congestion relief");
Check(mood.Observe(1f, .1f, true) == TrafficMoodChange.None &&
    mood.Observe(2f, .1f, true) == TrafficMoodChange.Clear, "sustained genuine recovery has a cue");
Console.WriteLine("PASS gradual tension envelope and one-shot congestion recovery");

var audible = new AirportModel(42);
audible.Data.nextSpawn = 1000;
var heard = new List<AirportCue>();
audible.Cue += heard.Add;
Check(audible.Assign(1, 1), "reserve for sound test");
Advance(audible, 45);
Check(audible.Depart(1), "clear for sound test");
Advance(audible, 27);
Check(heard.SequenceEqual(new[] {AirportCue.Gate, AirportCue.Clearance, AirportCue.Touchdown, AirportCue.Service, AirportCue.Departure}),
    "gameplay cues follow real operations and each occurs once");
Console.WriteLine("PASS gate-to-departure semantic cue sequence");

static int CountTicks(int fps, int speed, int seconds)
{
    var clock = new FixedSimulationClock();
    int count = 0;
    for (int frame = 0; frame < fps * seconds; frame++)
    {
        clock.BeginFrame(1d / fps, speed);
        while (clock.TryConsumeTick()) count++;
    }
    return count;
}
foreach (int speed in new[] {1, 2, 3})
    Check(CountTicks(30, speed, 10) == 200 * speed && CountTicks(60, speed, 10) == 200 * speed,
        "fixed clock runs identical tick counts at both presentation rates");
var stalledClock = new FixedSimulationClock();
stalledClock.BeginFrame(6, 3);
int catchup = 0;
while (stalledClock.TryConsumeTick()) catchup++;
Check(catchup == 8, "long stalls cannot trigger unbounded work in one frame");
stalledClock.Reset();
stalledClock.BeginFrame(1d / 60, 1);
Check(!stalledClock.TryConsumeTick(), "pause clears old clock debt");
Console.WriteLine("PASS 30/60 FPS fixed step, 1×–3× speed and bounded catch-up");

var thermal = new ThermalFrameBudget();
Check(thermal.Observe(false, 0, 10) == 60 && thermal.Observe(true, 0, 11) == 30, "manual cap");
Check(thermal.Observe(false, 2, 20) == 30 && thermal.Observe(false, 1, 44) == 30 &&
    thermal.Observe(false, 0, 46) == 60, "thermal hysteresis lowers cap and recovers");
Console.WriteLine("PASS manual and thermal frame caps with cooldown");

var heap = new RouteFrontier(8);
heap.Offer(3, 17); heap.Offer(5, 4); heap.Offer(2, 17); heap.Offer(3, 4);
Check(heap.Pop(out int firstNode) && firstNode == 3 &&
    heap.Pop(out int secondNode) && secondNode == 5 &&
    heap.Pop(out int lastNode) && lastNode == 2 && !heap.Pop(out _), "decrease-key preserves deterministic insertion ties");
heap.Offer(1, 2); heap.Reset();
Check(!heap.Pop(out _), "route searches reuse a clean frontier");
Console.WriteLine("PASS A* frontier decrease-key, tie order and reset");

string workerFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airport-worker-" + Guid.NewGuid());
try
{
    var journalWorker = new CheckpointWriter(new SessionJournal(workerFolder), null);
    for (int i = 0; i < 40; i++) journalWorker.Schedule(i.ToString());
    Check(journalWorker.Flush(4000) &&
        new SessionJournal(workerFolder).Load(value => int.TryParse(value, out _)) == "39",
        "serialized background writes end with the newest snapshot");
    string limitedFolder = System.IO.Path.Combine(workerFolder, "oversized");
    var smallJournal = new SessionJournal(limitedFolder);
    Check(smallJournal.Store("known-good") && smallJournal.Store("replace-me"), "build a known backup pair");
    System.IO.File.WriteAllBytes(System.IO.Path.Combine(limitedFolder, "session-1.json"), new byte[4 * 1024 * 1024 + 1]);
    Check(new SessionJournal(limitedFolder).Load(value => value.Length < 20) == "known-good",
        "oversized corrupted save falls back to the previous slot");
}
finally
{
    if (System.IO.Directory.Exists(workerFolder)) System.IO.Directory.Delete(workerFolder, true);
}
Console.WriteLine("PASS asynchronous newest-checkpoint ordering and oversized save handling");

var dense = new AirportModel(362);
dense.Data.budget = 500;
var workPlan = new List<int>();
bool Pave(int from, int to)
{
    int cost = dense.Plan(from, to, workPlan);
    return cost == 0 || dense.BuildTaxiway(workPlan, cost);
}
for (int y = 6; y <= 9; y++)
    Check(Pave(Node(5,y), Node(20,y)), "dense network lateral routes");
for (int x = 6; x < 20; x++)
{
    Check(Pave(Node(x,6), Node(x,9)), "dense network connectors");
    if (x == 9 || x == 15) continue;
    Check(Pave(Node(x,6), Node(x,5)) && dense.BuildGate(Node(x,5), x % 2 == 0), "dense stand expansion");
}
Check(dense.Data.gates.Count >= 12 && dense.Data.taxiways.Count >= 100, "stress fixture has a materially larger graph");
int concurrent = 0, sampledTicks = 0;
long startAlloc = GC.GetAllocatedBytesForCurrentThread();
var watch = System.Diagnostics.Stopwatch.StartNew();
for (int tick = 0; tick < 36000 && !dense.Ended; tick++)
{
    Dispatch(dense);
    dense.Tick();
    if (tick % 20 == 0)
    {
        int moving = 0;
        foreach (var aircraft in dense.Data.flights) if (aircraft.next >= 0 || aircraft.OnRunway) moving++;
        concurrent = Math.Max(concurrent, moving);
        Check(IsValidSave(dense.Data), "large-network reservation and snapshot invariants");
    }
    sampledTicks++;
}
watch.Stop();
long bytesUsed = GC.GetAllocatedBytesForCurrentThread() - startAlloc;
Check(dense.Data.flightsHandled >= 25 && dense.Data.time >= 400 && concurrent >= 3, "sustained stress traffic is processed");
Console.WriteLine($"PASS dense stress: {dense.Data.gates.Count} gates, {dense.Data.taxiways.Count} taxi links, peak {concurrent} moving, {dense.Data.flightsHandled} departures over {dense.Data.time/60:0.0} simulation min");
Console.WriteLine($"MEASURE Linux .NET harness incl. checks: {sampledTicks} ticks in {watch.Elapsed.TotalMilliseconds:0.0} ms, {dense.RouteSearches} searches, {bytesUsed} allocated bytes on calling thread");

static string PlayAtRenderRate(int fps, JsonSerializerOptions serialization)
{
    var airport = new AirportModel(117);
    var clock = new FixedSimulationClock();
    for (int frame = 0; frame < fps * 80; frame++)
    {
        int second = frame / fps;
        if (second >= 22 && second < 28)
        {
            clock.Reset();
            continue;
        }
        int rate = second < 34 ? 1 : second < 57 ? 2 : 3;
        clock.BeginFrame(1d / fps, rate);
        while (clock.TryConsumeTick())
        {
            Dispatch(airport);
            airport.Tick();
        }
    }
    return JsonSerializer.Serialize(airport.Data, serialization);
}
Check(PlayAtRenderRate(30, options) == PlayAtRenderRate(60, options),
    "saved session remains identical when frame rate changes, including pause and mixed speeds");
Console.WriteLine("PASS 30/60 FPS run produces the same airport snapshot across pause and speed changes");

string blockedFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "airport-io-failure-" + Guid.NewGuid());
try
{
    System.IO.File.WriteAllText(blockedFolder, "a file where the save directory should be");
    var retryWriter = new CheckpointWriter(new SessionJournal(blockedFolder), null);
    retryWriter.Schedule("checkpoint");
    Check(!retryWriter.Flush(4000), "storage failure is surfaced without throwing");
    System.IO.File.Delete(blockedFolder);
    retryWriter.Schedule("checkpoint");
    Check(retryWriter.Flush(4000) && new SessionJournal(blockedFolder).Load(value => value == "checkpoint") == "checkpoint",
        "same snapshot can be retried once storage is available");
}
finally
{
    if (System.IO.File.Exists(blockedFolder)) System.IO.File.Delete(blockedFolder);
    if (System.IO.Directory.Exists(blockedFolder)) System.IO.Directory.Delete(blockedFolder, true);
}
Console.WriteLine("PASS storage errors leave gameplay usable and allow a successful retry");
