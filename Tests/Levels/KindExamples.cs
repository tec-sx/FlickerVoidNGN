namespace Straylight.Levels.Tests;

/// <summary>
/// The rows the round trip reads, at least one for every kind any level declares: a new kind adds its own here, or
/// <see cref="ComponentKindTests"/> fails naming it.
/// </summary>
public static class KindExamples
{
    public const string Person = "00000000000000a1";
    public const string Camera = "00000000000000a2";
    public const string Rail = "00000000000000a3";
    public const string Post = "00000000000000a4";
    public const string Fitting = "00000000000000a5";

    /// <summary>What the examples name: a person with a body's joints, a camera, a rail, a body that stands and a fitting.</summary>
    public const string Named = """
        { "id": "00000000000000a1", "name": "Person", "animator": { "actor": "Kits/Creatures/Biped/Person.slcharacter" } },
        { "id": "00000000000000a2", "name": "Camera", "camera": { } },
        { "id": "00000000000000a3", "name": "Rail", "rail": { "points": [[0, 0, 0], [10, 0, 0]] } },
        { "id": "00000000000000a4", "name": "Post", "rigidBody": { "shape": { "box": [0.1, 1, 0.1] } } },
        { "id": "00000000000000a5", "name": "Fitting", "fitting": { "width": 1, "height": 2.1, "anchor": "bottom" } }
        """;

    private const string Volume = "\"volume\": { \"shape\": \"box\", \"size\": [4, 3, 5] }";
    private const string Body = "\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"box\": [0.4, 1, 0.05] }, \"mass\": 20 }";
    private const string Shape = "{ \"kind\": \"Area.Yard\", \"activatedBy\": \"Role.Keeper\", \"shape\": { \"box\": [2, 1, 3] } }";

    public static readonly KindExample[] All = new KindExample[]
    {
        // Root.
        new KindExample("transform", "{ \"position\": [1, 2, 3], \"rotation\": [0, 0.6, 0, 0.8], \"scale\": [1, 2, 3] }"),
        new KindExample("tags", "[ \"Role.Keeper\", \"Status.Tired\" ]"),
        new KindExample("volume", "{ \"shape\": \"box\", \"size\": [4, 3, 5] }"),
        new KindExample("volume", "{ \"shape\": \"ball\", \"size\": [4, 4, 4] }"),
        new KindExample("rail", "{ \"points\": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], \"closed\": true }"),

        // Gameplay.
        new KindExample("rigidBody", "{ \"kind\": \"dynamic\", \"shape\": { \"box\": [0.4, 0.5, 0.6] }, \"mass\": 20, \"friction\": 0.7, \"restitution\": 0.1, \"layer\": \"character\", \"obstacle\": true }"),
        new KindExample("rigidBody", "{ \"kind\": \"static\", \"shape\": { \"capsule\": [0.3, 1.8] }, \"friction\": 0.7, \"restitution\": 0.1, \"layer\": \"moving\", \"obstacle\": false }"),
        new KindExample("trigger", Shape),
        new KindExample("trigger", "{ \"kind\": \"Area.Yard\", \"activatedBy\": \"Role.Keeper\" }", Volume),
        new KindExample("joint", "{ \"type\": \"hinge\", \"parent\": \"" + Post + "\", \"point\": [0, 0, 0.45], \"axis\": [1, 0, 0], \"min\": -100, \"max\": 90, \"maxForce\": 500, \"target\": 30, \"speed\": 45 }", Body),
        new KindExample("joint", "{ \"type\": \"slider\", \"parent\": \"" + Post + "\", \"axis\": [1, 0, 0], \"min\": -1, \"max\": 2, \"maxForce\": 500, \"target\": 0.5, \"speed\": 0.25 }", Body),
        new KindExample("mover", "{ \"speed\": 1.2, \"runSpeed\": 3, \"turnSpeed\": 200, \"groundOffset\": 0.9, \"rootMotion\": true }"),
        new KindExample("perceiver", "{ \"sightRange\": 12, \"sightAngle\": 100, \"hearingRange\": 17, \"eyeHeight\": 1.5, \"lineOfSight\": false, \"interval\": 0.3, \"nearRange\": 1.2, \"notices\": \"Perceivable.Person\" }"),
        new KindExample("senses", "{ \"focusAngle\": 50, \"periphery\": 0.4, \"smellRange\": 3, \"noticeSeconds\": 2, \"holdSeconds\": 4, \"loseSeconds\": 5, \"calmSeconds\": 30, \"rememberHours\": 48, \"watch\": false, \"circle\": \"Circle.Inn\", \"tellRange\": 8 }", "\"perceiver\": { \"sightRange\": 12, \"sightAngle\": 100, \"hearingRange\": 17 }"),
        new KindExample("footsteps", "{ \"stride\": 0.6, \"sneakLoudness\": 0.1, \"walkLoudness\": 0.4, \"runLoudness\": 0.9 }"),
        new KindExample("soundPortal", "{ \"size\": [1.2, 2.1], \"closedLoss\": 10, \"open\": 0.5, \"leaf\": \"" + Post + "\" }"),
        new KindExample("soundMask", "{ \"loudness\": 0.7, \"range\": 6, \"whilePlaying\": true }"),
        new KindExample("sightScreen", "{ \"size\": [2, 1.5, 0.2], \"passes\": 0.3 }"),
        new KindExample("perceivable", "{ \"height\": 1.6, \"kind\": \"Perceivable.Person\" }"),
        new KindExample("animator", "{ \"actor\": \"Kits/Creatures/Biped/Person.slcharacter\", \"plays\": { \"FullBody\": \"Clips/Sit.slclip\" }, \"parameters\": { \"Sitting\": 1 }, \"fade\": 0.3, \"speed\": 0.5, \"measureMotion\": false }"),
        new KindExample("animator", "{ \"skeleton\": \"Kits/Creatures/Biped/Humanoid.slskeleton\", \"model\": \"Kits/Creatures/Biped/Person.glb\" }"),
        new KindExample("socket", "{ \"joint\": \"hand_r\", \"carrier\": \"" + Person + "\", \"offset\": [0, 0.05, 0], \"rotation\": [0, 0.6, 0, 0.8] }"),
        new KindExample("reach", "{ \"point\": [0, 1, 0.05], \"span\": 0.2, \"face\": [0, 0, 1], \"twoSided\": true, \"stand\": [0, 0, 0.6], \"sweep\": { \"pivot\": [-0.45, 0, 0], \"radius\": 0.9, \"front\": false }, \"places\": { \"Handle\": { \"position\": [0.4, 1, 0.05], \"rotation\": [0, 0.6, 0, 0.8] } } }"),

        // Presentation.
        new KindExample("solid", "{ \"box\": [2.2, 0.9, 0.95], \"material\": \"Engine/Rendering/Materials/Brass.slmat\", \"body\": \"dynamic\", \"mass\": 12, \"obstacle\": true }"),
        new KindExample("solid", "{ \"points\": [[0, 0, 0], [1, 0, 0], [0, 0, 1], [0, 1, 0]], \"faces\": [[0, 1, 2], [0, 3, 1], [0, 2, 3], [1, 3, 2]], \"obstacle\": false }"),
        new KindExample("solid", "{ \"file\": \"Solids/Wedge.slsolid\", \"body\": \"none\" }"),
        new KindExample("meshLook", "{ \"mesh\": \"Kits/Creatures/Biped/Person.glb\", \"materials\": [ \"Engine/Rendering/Materials/Brass.slmat\" ], \"flags\": [ \"uncut\", \"greyed\" ], \"visible\": false, \"layer\": 3 }"),
        new KindExample("screen", "{ \"view\": \"Signs/Open.slview\", \"size\": [2, 1], \"density\": 120, \"material\": \"Engine/Rendering/Materials/Brass.slmat\", \"laid\": 0.3, \"pointer\": true }"),
        new KindExample("instanceBatch", "{ \"mesh\": \"Kits/Creatures/Biped/Person.glb\", \"materials\": [ \"Engine/Rendering/Materials/Brass.slmat\" ], \"minScale\": 0.8, \"maxScale\": 1.2, \"visible\": false, \"layer\": 3, \"copies\": [ [1, 2, 3, 90, 0.6, 2, 40], [4, 5, 6, 45, 1, 1, 200] ] }"),
        new KindExample("touches", "{ \"radius\": 0.45 }"),
        new KindExample("pointLight", "{ \"color\": [1, 0.8, 0.6], \"intensity\": 4, \"range\": 6, \"sourceRadius\": 0.07, \"castsShadows\": true, \"on\": false, \"layer\": 3 }"),
        new KindExample("spotLight", "{ \"color\": [1, 0.8, 0.6], \"intensity\": 4, \"range\": 6, \"innerAngle\": 25, \"outerAngle\": 42, \"sourceRadius\": 0.07, \"castsShadows\": true, \"cookie\": \"Engine/Rendering/Reflections/Quarry.dds\", \"on\": false, \"layer\": 3 }"),
        new KindExample("fog", "{ \"density\": 0.15, \"color\": [1, 0.9, 0.8], \"edgeSoftness\": 0.4, \"heightFalloff\": 0.5, \"noise\": 0.6, \"noiseScale\": 3, \"windSpeed\": 0.7, \"layer\": 3 }", Volume),
        new KindExample("indoor", "{ \"ambient\": 0.3, \"outsideMuted\": 0.7, \"layer\": 3 }", Volume),
        new KindExample("probes", "{ \"counts\": [2, 1, 1], \"baked\": \"Light/Hall.slprobes\", \"layer\": 3 }", Volume),
        new KindExample("decal", "{ \"material\": \"Engine/Rendering/Materials/Brass.slmat\", \"opacity\": 0.5, \"order\": -2, \"tiling\": [3, 2], \"layer\": 3 }", Volume),
        new KindExample("coat", "{ \"file\": \"Scenes/Yard/House.slcoat\", \"layers\": [ \"Engine/Rendering/Materials/Brass.slmat\", null, \"Engine/Rendering/Materials/Wood.slmat\" ], \"layer\": 3 }"),
        new KindExample("soundEmitter", "{ \"sound\": \"Sounds/Hum.slsound\", \"playing\": false, \"volume\": 0.5 }"),
        new KindExample("audioRoom", "{ \"wet\": 0.4, \"size\": 0.6, \"damping\": 0.7, \"mix\": \"Mix.Cellar\" }", "\"trigger\": { \"kind\": \"Room\", \"shape\": { \"box\": [2, 1, 3] } }"),
        new KindExample("camera", "{ \"fieldOfView\": 40, \"near\": 0.2, \"far\": 150, \"lens\": \"Cameras/Main.sllens\", \"shake\": { \"position\": 0.09, \"rotation\": 0.7, \"frequency\": 8, \"falloff\": 3, \"constant\": 0.1 }, \"punch\": { \"amount\": 0.13, \"attack\": 0.07, \"release\": 0.36 }, \"limits\": { \"min\": [-10, 0, -10], \"max\": [10, 8, 10] } }"),
        new KindExample("camera", "{ \"projection\": \"orthographic\", \"height\": 12 }"),
        new KindExample("follow", "{ \"target\": \"" + Person + "\", \"offset\": [0, 5, 10], \"inTargetSpace\": true, \"settle\": 0.4, \"maxLag\": 3, \"look\": \"target\", \"lookOffset\": [0, 1, 0], \"turnSettle\": 0.2 }", "\"camera\": { }"),
        new KindExample("boom", "{ \"length\": 5, \"cameraRotation\": [0, 0.6, 0, 0.8], \"yaw\": 20, \"pitch\": 10, \"minPitch\": -70, \"maxPitch\": 60, \"radius\": 0.3, \"layers\": [ \"moving\" ], \"settle\": 0.1, \"turnSettle\": 0.2, \"returnSettle\": 0.4 }", "\"camera\": { }"),
        new KindExample("cameraRail", "{ \"rail\": \"" + Rail + "\", \"target\": \"" + Person + "\", \"drive\": \"distance\", \"distance\": 2, \"ahead\": 1, \"look\": \"along\", \"lookOffset\": [0, 1, 0], \"settle\": 0.3, \"turnSettle\": 0.2 }", "\"camera\": { }"),

        // Interface.
        new KindExample("turntable", "{ \"speed\": 20, \"dragSpeed\": 0.5 }"),

        // Extensions.
        new KindExample("flock", "{ \"count\": 12, \"size\": [20, 5, 9], \"speed\": 6, \"sight\": 3, \"spacing\": 0.5 }"),
        new KindExample("terrain", "{ \"file\": \"Scenes/Hill.slterrain\" }"),
        new KindExample("terrainPath", "{ \"points\": [[0, 1, 0], [22, 1.5, 4], [41, 2, 18]], \"width\": 5, \"widths\": [5, 6, 4], \"bank\": 3, \"mode\": \"raise\", \"layer\": \"Road\" }"),
        new KindExample("terrainArea", "{ \"outline\": [[0, 0], [18, 0], [18, 12], [0, 12]], \"height\": 16, \"bank\": 4, \"mode\": \"lower\", \"layer\": \"Road\", \"hole\": true }"),
        new KindExample("water", "{ \"shape\": \"river\", \"look\": \"Extensions/Water/Looks/MountainRiver.slwater\", \"points\": [[12, 31, 4, 5, 0.8, 1.2], [30, 30.4, 9, 6, 0.9, 1]], \"carve\": true, \"bank\": 2, \"sound\": false }"),
        new KindExample("water", "{ \"shape\": \"lake\", \"outline\": [[-30, -18], [33, -9], [-6, 24]], \"depth\": 3, \"carve\": true, \"bank\": 2, \"heading\": 40 }"),
        new KindExample("water", "{ \"shape\": \"sea\", \"look\": \"Extensions/Water/Looks/GreySea.slwater\", \"heading\": 250, \"shore\": 512 }"),
        new KindExample("floats", "{ \"buoyancy\": 1.8, \"linearDrag\": 0.7, \"angularDrag\": 0.1, \"wake\": 0.5, \"extent\": [0.4, 0.3, 0.6] }", Body),
        new KindExample("wades", "{ \"floatDepth\": 1.4, \"swims\": false }", "\"mover\": { \"speed\": 1.2 }"),
        new KindExample("foliage", "{ \"plant\": \"Foliage/Oak.slfoliage\", \"variant\": 2, \"scale\": 1.2 }"),
        new KindExample("foliageScatter", "{ \"shape\": \"box\", \"size\": [12, 8], \"height\": 16, \"seed\": 9, \"plants\": [ { \"plant\": \"Foliage/Oak.slfoliage\", \"spacing\": 4, \"density\": 0.5, \"slope\": [0, 30], \"altitude\": [0, 80], \"layer\": \"Road\", \"layerLeast\": 0.25, \"noise\": [24, 0.5], \"keepsClear\": 2.5, \"scale\": [0.5, 1.25] }, { \"plant\": \"Foliage/Grass.slfoliage\" } ] }"),
        new KindExample("foliageScatter", "{ \"shape\": \"disc\", \"radius\": 6, \"plants\": [ { \"plant\": \"Foliage/Grass.slfoliage\" } ] }"),
        new KindExample("foliageField", "{ \"file\": \"Scenes/Hill.Foliage.slfield\", \"palette\": [ { \"plant\": \"Foliage/Reed.slfoliage\", \"spacing\": 0.5, \"shore\": [0, 1.5], \"depth\": [0, 0.5] }, { \"plant\": \"Foliage/Grass.slfoliage\", \"keepsClear\": 2 } ] }"),
        new KindExample("building", """
            { "wall": 0.25, "floor": 0.15, "material": "Engine/Rendering/Materials/Concrete.slmat", "storeys": [ { "level": 0.5, "height": 3.1, "ceiling": true,
              "corners": [ { "id": 1, "x": 0, "z": 0 }, { "id": 2, "x": 6, "z": 0 }, { "id": 3, "x": 6, "z": 4 }, { "id": 4, "x": 0, "z": 4 } ],
              "walls": [ { "id": 5, "from": 1, "to": 2, "outside": true, "thickness": 0.35 }, { "id": 6, "from": 2, "to": 3, "outside": true, "bulge": 0.4, "segments": 6 },
                { "id": 7, "from": 3, "to": 4, "outside": true, "height": 2.5 }, { "id": 8, "from": 4, "to": 1, "outside": true } ],
              "openings": [ { "id": 11, "wall": 5, "along": 3, "width": 1.1, "height": 2, "anchor": "free", "lift": 0.3, "corners": [ 0.1, { "size": [0.2, 0.3], "profile": "pointed", "amount": 0.5 }, 0, 0 ],
                "frame": 0.07, "window": false, "glass": true, "fitting": "00000000000000a5" } ],
              "rooms": [ { "name": "Hall", "x": 3, "z": 2.5, "ambient": 0.25, "outsideMuted": 0.75 } ],
              "pillars": [ { "id": 20, "x": 1, "z": 2, "size": 0.45, "round": true } ], "cornerPillars": true, "cornerPillarSize": 0.55 } ] }
            """),
        new KindExample("fitting", "{ \"width\": 1.8, \"height\": 1.7, \"anchor\": \"free\", \"lift\": 0.2, \"corners\": [0.1, 0.2, 0.3, 0.4], \"frame\": 0.07, \"window\": false, \"glass\": true, "
            + "\"door\": { \"leaves\": 2, \"motion\": \"swing\", \"hinge\": \"left\", \"slide\": \"right\", \"opens\": \"in\", \"angle\": 80, \"thickness\": 0.06, \"margin\": 0.03, \"handleHeight\": 1.1, \"handleInset\": 0.12, \"windowWidth\": 0.3, \"windowHeight\": 0.4, \"windowFrom\": 1.3, \"windowGlass\": false }, \"resize\": true }"),
        new KindExample("prop", "{ \"file\": \"Extensions/Props/Crate.slprop\", \"variant\": \"Red\", \"wear\": 0.5, \"body\": \"still\", \"broke\": [{ \"type\": \"igniteProp\" }] }"),
        new KindExample("vehicle", "{ \"file\": \"Extensions/Vehicles/SmallCar.slvehicle\", \"locked\": true, \"lamps\": true, \"condition\": [1, 0.5, 1, 0.25] }"),
        new KindExample("startCamera", "{ \"transition\": { \"type\": \"fade\", \"seconds\": 0.4, \"inSeconds\": 1, \"color\": [0.1, 0.2, 0.3] } }", "\"camera\": { }"),
        new KindExample("cameraCue", "{ \"camera\": \"" + Camera + "\", \"switch\": \"push\", \"transition\": { \"type\": \"blend\", \"seconds\": 2, \"ease\": \"easeIn\" }, \"on\": \"both\", \"exitCamera\": \"" + Camera + "\", \"exitTransition\": { \"type\": \"dissolve\", \"seconds\": 0.7 }, \"once\": true, \"when\": [ { \"type\": \"fact\", \"fact\": \"Found.Key\" } ] }", "\"trigger\": " + Shape),
        new KindExample("sceneEnvironment", "{ \"environment\": \"Environments/Yard.slenv\", \"speed\": 60, \"startHour\": 18, \"startDay\": 3, \"latitude\": 40, \"north\": 10, \"declination\": 5 }"),
        new KindExample("sceneMusic", "{ \"music\": \"Music/Street.slmusic\", \"ambience\": \"Music/Birds.slmusic\" }"),

        // Kits.
        new KindExample("interactor", "{ \"definition\": \"Interactor.Person\", \"focus\": \"pointer\" }"),
        new KindExample("interactable", "{ \"definition\": \"Interactable.Bell\", \"enabled\": false }"),
        new KindExample("lock", "{ \"locked\": false, \"needs\": { \"key\": \"Lock.Needs\", \"text\": \"Locked\", \"note\": \"a gate\" } }"),
        new KindExample("toggle", "{ \"on\": true, \"onEffects\": [ { \"type\": \"setFact\", \"fact\": \"Lamp.Lit\" } ], \"offEffects\": [ { \"type\": \"setFact\", \"fact\": \"Lamp.Lit\", \"value\": false } ] }"),
        new KindExample("attributes", "{ \"sheet\": \"Person.Keeper\", \"values\": [ { \"attribute\": \"Skill.Eyes\", \"value\": 4 } ], \"modifiers\": [ \"Perk.Keen\" ] }"),
        new KindExample("inventory", "{ \"capacity\": 20, \"maxWeight\": 30, \"money\": 5, \"items\": [ { \"item\": \"Item.Ale\", \"count\": 2 }, { \"item\": \"Item.Coat\", \"count\": 1 } ], \"worn\": [ \"Item.Coat\" ] }"),
        new KindExample("pickup", "{ \"item\": \"Item.Ale\", \"count\": 3 }"),
        new KindExample("mapMarker", "{ \"definition\": \"Marker.Inn\", \"label\": { \"key\": \"Marker.Inn.Label\", \"text\": \"The Lantern\" }, \"discoveredFact\": \"Found.Inn\", \"enabled\": false }"),
        new KindExample("player", "{ }"),
        new KindExample("dialogue", "{ \"speaker\": \"Speaker.Keeper\", \"conversation\": \"Flows/Keeper.slflow\" }"),
    };
}
