using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

// Room 01 additions are composed on the Orbit scene's existing traversal and entry anchors.
public sealed class CourtyardInvestigationScene : MonoBehaviour
{
    readonly List<Object> localAssets = new List<Object>();
    readonly List<Light> lamps = new List<Light>();
    Transform leftDoor, rightDoor;
    Material lanternGlass;
    CourtyardLibraryFacade libraryFacade;
    public Vector3 LibraryArrival { get; private set; }

    public static CourtyardInvestigationScene Install(CourtyardChapter chapter)
    {
        var scene = new GameObject("Room 01 — Courtyard investigation").AddComponent<CourtyardInvestigationScene>();
        var interactions = FindObjectsOfType<CourtyardInteraction>();
        var chapel = interactions.Single(item => item.kind == CourtyardInteraction.Kind.Evidence);
        var warning = interactions.Single(item => item.kind == CourtyardInteraction.Kind.Inscription);
        var exit = interactions.Single(item => item.kind == CourtyardInteraction.Kind.LibraryDoor);
        scene.BuildChapel(chapel.transform.Find("Interior clue surface"));
        scene.BuildArcade(chapter.CourtyardVillagerModel);
        scene.BuildTomb(warning);
        scene.BuildCornerSecrets(chapel, warning);
        scene.BuildLibrary(chapter, exit);
        return scene;
    }

    static Transform Exhibit(string asset, string label, Transform parent, Vector3 point)
    {
        var model = Instantiate(Resources.Load<GameObject>(asset), parent, false).transform;
        model.name = label;
        model.localPosition = point;
        return model;
    }

    void BuildChapel(Transform surface)
    {
        var wall = Exhibit("Marked limestone", "Silver cuts and chapel runes", transform, Vector3.zero);
        wall.SetPositionAndRotation(surface.position, surface.rotation);
    }

    void BuildArcade(GameObject villagerModel)
    {
        Vector3 spot = OnWalkway(new Vector3(-28.7f,7f,24.6f), 1.3f);
        var tally = Child("Courtyard interaction — the bodies and the tally", transform, spot);
        var interaction = tally.gameObject.AddComponent<CourtyardInteraction>();
        interaction.kind = CourtyardInteraction.Kind.Tally;
        interaction.stableId = "room01.tally";
        interaction.prompt = "Check the bodies and slate";
        interaction.range = 1.75f;

        // Display faces the hall. The bodies and cart sit to the rear of the interaction point.
        var scene = Child("Arcade body staging", tally, new Vector3(-.4f,0,1.26f));
        var stone = Material("Arcade lantern stone", new Color(.30f,.27f,.23f));
        var crate = GameObject.Find("Camp crate");
        var oak = crate && crate.TryGetComponent(out MeshRenderer boards) && boards.sharedMaterial
            ? boards.sharedMaterial : Material("Dark rough oak", new Color(.28f,.182f,.11f));
        var iron = Material("Blackened iron", new Color(.12f,.115f,.10f));
        var paper = Material("Tally and numbered tags", new Color(.65f,.51f,.32f));
        var ink = Material("Tally ink", new Color(.11f,.074f,.042f));

        var cart = Child("Empty handcart", scene, new Vector3(1.62f,0,-.45f));
        var wheelMesh = CartWheel();
        Cylinder(cart,"Iron axle",new Vector3(0,.30f,-.12f),new Vector3(.065f,.598f,.065f),Quaternion.Euler(0,0,90),iron);
        for (int i = 0; i < 5; i++)
            Box(cart,"Cart floor plank",new Vector3((i-2)*.18f,.39f,0),new Vector3(.169f,.10f,1.44f),oak);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            for(int row=0;row<3;row++)
                Box(cart,"Cart rail",new Vector3(sign*.46f,.472f+row*.105f,-.02f),new Vector3(.062f,.09f,1.51f),oak);
            foreach(float z in new[]{-.65f,.54f})
                Box(cart,"Iron collar",new Vector3(sign*.496f,.55f,z),new Vector3(.026f,.39f,.053f),iron);
            Box(cart,"Cart handle",new Vector3(sign*.41f,.39f,-.86f),new Vector3(.08f,.08f,.66f),oak);
            var wheel = Child("Oak wheel with iron rim",cart,new Vector3(sign*.551f,.30f,-.12f));
            wheel.gameObject.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
            wheel.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[]{oak,iron};
            Cylinder(cart,"Wooden hub",new Vector3(sign*.551f,.30f,-.12f),new Vector3(.132f,.068f,.132f),Quaternion.Euler(0,0,90),oak);
        }
        Box(scene,"Tally stand",new Vector3(1.04f,.41f,.30f),new Vector3(.35f,.82f,.34f),stone);
        var slate = Exhibit("Arcade register", "Register tally", scene, new Vector3(1.04f,.841f,.30f));
        slate.localRotation = Quaternion.Euler(90f, -6f, 0);
        var pile = Child("Exposed villager pile", scene, new Vector3(-.34f,0,.28f));
        if (villagerModel)
        {
            var poses = new[]
            {
                (new Vector3(-.48f,.18f,-.51f), new Vector3(90, 39, 12)),
                (new Vector3(.32f,.23f,.49f), new Vector3(-87, 230, -19)),
                (new Vector3(.27f,.43f,-.27f), new Vector3(88, 307, 19))
            };
            for (int i = 0; i < poses.Length; i++)
                PoseVillager(villagerModel, pile, poses[i].Item1, poses[i].Item2, i, paper, ink, oak);
        }
        else Debug.LogError("Assign the courtyard villager model in Courtyard_Orbit.");
        Lamp(scene,"Last vigil lamp",new Vector3(.97f,1.08f,.53f),.75f,3.5f);
    }

    void BuildTomb(CourtyardInteraction warning)
    {
        var best = warning.transform.position;
        // The tomb and its western access strip sit above the original terrace marker.
        // Use the highest connected walkable point beside the main sarcophagus.
        var path = new NavMeshPath();
        for (float z = 35; z <= 41; z += .5f)
        for (float x = 8; x <= 14; x += .5f)
        {
            var probe = new Vector3(x, 10.5f, z);
            if (NavMesh.SamplePosition(probe, out var hit, 1.9f, NavMesh.AllAreas) &&
                hit.position.x >= 7.5f && hit.position.z >= 34.5f && hit.position.y > best.y + .03f &&
                NavMesh.CalculatePath(warning.transform.position, hit.position, NavMesh.AllAreas, path) &&
                path.status == NavMeshPathStatus.PathComplete)
                best = hit.position;
        }
        if (best.y < 7.5f)
            Debug.LogWarning("Room 01: the original tomb NavMesh has no connected summit beside the main sarcophagus.");
        warning.transform.position = best;
        warning.range = 1.4f;
        warning.prompt = "Read the carved warning";
        var mark = Exhibit("Elias marker", "Elias's warning stone and east trail mark",
            transform, best + new Vector3(.52f,0,.42f));
        mark.localRotation = Quaternion.Euler(0,10,0);
        Lamp(mark,"Candle by the warning",new Vector3(-.31f,.36f,-.12f),.55f,3f);
    }

    void BuildCornerSecrets(CourtyardInteraction chapel, CourtyardInteraction warning)
    {
        // Antidote Fragment 1/3 tucked in the ruined chapel outer corner.
        Vector3 fragAnchor = chapel.transform.position + new Vector3(-4.2f, 0f, -3.4f);
        if (NavMesh.SamplePosition(fragAnchor, out var fragHit, 4.5f, NavMesh.AllAreas))
            fragAnchor = fragHit.position;
        else
            fragAnchor = OnWalkway(chapel.transform.position + new Vector3(-2.5f, 0f, -2.0f), 3.0f);

        var fragNode = Child("Courtyard corner — cure fragment", transform, fragAnchor);
        var fragInteract = fragNode.gameObject.AddComponent<CourtyardInteraction>();
        fragInteract.kind = CourtyardInteraction.Kind.CureFragment;
        fragInteract.stableId = "room01.cure_fragment";
        fragInteract.prompt = "Take the hunter's cure fragment";
        fragInteract.range = 2.2f;
        var fragModel = GothicRelicModels.CreateCureFragment(fragNode, Vector3.zero, true, 1.0f);
        fragModel.GetComponent<GothicRelicVisual>()?.SetTaken(UnifiedGameState.LoadCurrent().fragmentCourtyard);

        // Side carryable Purification Relic (R13) tucked in the western mausoleum corner.
        Vector3 relicAnchor = warning.transform.position + new Vector3(-4.0f, 0f, -2.2f);
        if (NavMesh.SamplePosition(relicAnchor, out var relicHit, 4.5f, NavMesh.AllAreas))
            relicAnchor = relicHit.position;
        else
            relicAnchor = OnWalkway(warning.transform.position + new Vector3(-1.8f, 0f, -1.5f), 3.0f);

        var relicNode = Child("Courtyard corner — purification relic", transform, relicAnchor);
        var relicInteract = relicNode.gameObject.AddComponent<CourtyardInteraction>();
        relicInteract.kind = CourtyardInteraction.Kind.PurificationRelic;
        relicInteract.stableId = "room01.purification_relic";
        relicInteract.prompt = "Take consecrated ash (purification relic)";
        relicInteract.range = 2.2f;
        var relicModel = GothicRelicModels.CreatePurificationRelic(relicNode, Vector3.zero, true, 1.0f);
        relicModel.GetComponent<GothicRelicVisual>()?.SetTaken(UnifiedGameState.LoadCurrent().HasClaimed("room01.purification_relic"));
    }

    void BuildLibrary(CourtyardChapter chapter, CourtyardInteraction exit)
    {
        var stone = Material("Vestibule limestone",new Color(.35f,.36f,.37f));
        var coping = Material("Cut limestone trim",new Color(.52f,.51f,.46f));
        var paving = Material("Vestibule paving",new Color(.24f,.26f,.28f));
        var shadow = Material("Dark interior mortar",new Color(.075f,.080f,.085f));
        var oak = Material("Library doors oak",new Color(.25f,.135f,.072f));
        var iron = Material("Door ironwork",new Color(.105f,.105f,.10f));
        var brass = Material("Library seal brass",new Color(.55f,.34f,.12f));
        var red = Material("Red threshold carving",new Color(.45f,.10f,.085f));
        lanternGlass = Material("Door lantern glass",new Color(.30f,.22f,.15f));
        var blocking = exit.gameObject.GetComponent<Collider>();
        if (blocking) blocking.enabled = false;

        BuildBridgeSign();
        var authored = chapter.gameObject.scene.GetRootGameObjects()
            .Select(root => root.GetComponent<CourtyardLibraryFacade>())
            .FirstOrDefault(facade => facade);
        if (authored)
        {
            libraryFacade = authored;
            libraryFacade.transform.SetParent(transform, true);
            chapter.libraryBarrier.enabled = false;
            chapter.libraryBarrier = libraryFacade.lockedBarrier;
            PositionLibraryExit(exit);
            Vector3 threshold = libraryFacade.transform.TransformPoint(new Vector3(0, 0, chapter.RequiresLibraryDoorInteraction ? -.55f : .58f));
            exit.transform.position = OnWalkway(threshold, .32f) + Vector3.up * .12f;
            exit.range = 1.65f;
            return;
        }

        Vector3 position = exit.transform.position;
        Vector3 approach = new Vector3(33.2f, position.y, -16.5f);
        var gate = Child("East-bank library vestibule", transform, position - new Vector3(0,.30f,0));
        gate.rotation = Quaternion.LookRotation(approach - position);

        for (int row = 0; row < 6; row++)
        for (int col = -2; col <= 2; col++)
        {
            Vector3 tile = new Vector3(col*.80f,-.10f,.34f+row*.65f);
            Vector3 world = gate.TransformPoint(tile);
            if (NavMesh.SamplePosition(world, out var floor, .50f, NavMesh.AllAreas))
            {
                tile.y = gate.InverseTransformPoint(floor.position).y-.067f;
                Box(gate,"Forecourt paving stone",tile,new Vector3(.78f,.09f,.63f),(row+col)%3==0?stone:paving);
            }
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Box(gate,"Vestibule masonry return",new Vector3(sign*2.03f,1.75f,-1.17f),new Vector3(.53f,3.5f,2.50f),stone,true);
            Box(gate,"Pier base",new Vector3(sign*1.87f,.14f,0),new Vector3(.89f,.28f,1.04f),coping);
            for (int course = 0; course < 6; course++)
                Box(gate,"Pier ashlar",new Vector3(sign*1.87f,.42f+course*.43f,0),new Vector3(.68f,.42f,.84f),course%2==0?stone:coping,true);
            var prior = new Vector3(sign*1.87f,2.76f,0);
            for (int course = 1; course <= 8; course++)
            {
                float t = course/8f;
                var next = new Vector3(sign*1.87f*(1-t),2.76f+1.87f*Mathf.Sin(t*Mathf.PI*.5f),0);
                var voussoir = Stroke(gate,"Pointed arch voussoir",prior,next,.27f,coping,.86f);
                voussoir.localScale += new Vector3(.15f,0,0);
                prior = next;
            }
            Box(gate,"Lamp bracket",new Vector3(sign*2.03f,2.05f,.54f),new Vector3(.12f,.09f,.32f),iron);
            Box(gate,"Lantern glazing",new Vector3(sign*2.03f,1.95f,.71f),new Vector3(.18f,.26f,.18f),lanternGlass);
            Box(gate,"Lantern cap",new Vector3(sign*2.03f,2.11f,.71f),new Vector3(.24f,.06f,.24f),iron);
            lamps.Add(Lamp(gate,"Library door lantern",new Vector3(sign*2.03f,1.96f,.86f),1.8f,7f));
        }
        Box(gate,"Vestibule canopy",new Vector3(0,3.32f,-1.25f),new Vector3(4.70f,.26f,2.73f),stone);
        Box(gate,"Annex floor",new Vector3(0,-.08f,-1.23f),new Vector3(3.41f,.15f,2.47f),paving);
        Box(gate,"Interior shadow behind the entrance",new Vector3(0,1.60f,-2.48f),new Vector3(4.03f,3.2f,.16f),shadow);
        Box(gate,"Inner passage surround",new Vector3(0,1.50f,-2.31f),new Vector3(2.36f,2.81f,.16f),stone);
        Box(gate,"Inner passage recess",new Vector3(0,1.34f,-2.215f),new Vector3(2.00f,2.51f,.035f),shadow);
        for (int i = -1; i <= 1; i++)
            Box(gate,"Library threshold slab",new Vector3(i*1.09f,.03f,.11f),new Vector3(1.08f,.11f,.52f),coping);
        var gable = new Mesh {
            name = "Pointed masonry above the vestibule",
            vertices = new[] { new Vector3(-1.80f,2.68f,.105f),new Vector3(1.80f,2.68f,.105f),
                new Vector3(1.30f,3.60f,.105f),new Vector3(0,4.55f,.105f),new Vector3(-1.30f,3.60f,.105f) },
            triangles = new[] {0,1,2,0,2,4,4,2,3}
        };
        gable.RecalculateNormals();
        var masonry = Child("Tympanum behind the book crest", gate, Vector3.zero);
        masonry.gameObject.AddComponent<MeshFilter>().sharedMesh = gable;
        masonry.gameObject.AddComponent<MeshRenderer>().sharedMaterial = stone;
        localAssets.Add(gable);
        Box(gate,"Library crest plaque",new Vector3(0,3.96f,.60f),new Vector3(.78f,.60f,.16f),stone);
        for (int sign = -1; sign <= 1; sign += 2)
            Stroke(gate,"Open book crest leaf",new Vector3(0,3.91f,.689f),
                new Vector3(sign*.25f,4.03f,.689f),.12f,brass,.03f);
        Mark(gate,new Vector3(1.20f,.18f,.51f),.28f,red,true);

        leftDoor = DoorLeaf(gate, -1, oak, iron, brass);
        rightDoor = DoorLeaf(gate, 1, oak, iron, brass);
        var barrier = Child("East vestibule door barrier",gate,new Vector3(0,1.55f,.15f)).gameObject.AddComponent<BoxCollider>();
        barrier.size = new Vector3(3.32f,3.10f,.45f);
        var obstacle = barrier.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = barrier.size;
        obstacle.carving = true;
        barrier.gameObject.AddComponent<CourtyardBarrier>();
        chapter.libraryBarrier.enabled = false;
        chapter.libraryBarrier = barrier;
        PositionLibraryExit(exit);
    }

    void PositionLibraryExit(CourtyardInteraction exit)
    {
        var forecourt = new Vector3(33.9f,.33f,-18.1f);
        LibraryArrival = OnWalkway(forecourt,.55f);
        exit.transform.position = LibraryArrival + Vector3.up*.12f;
        exit.range = 2.35f;
    }

    void BuildBridgeSign()
    {
        var anchor = GameObject.Find("Bridge bend wayfinding anchor");
        var foot = anchor ? anchor.transform.position : new Vector3(31.75f,.60f,-12.80f);
        var sign = Exhibit("Library waypost", "Library wayfinding at the east bridgehead", transform, foot);
        sign.rotation = Quaternion.LookRotation(new Vector3(1,0,-.10f));
    }

    Transform DoorLeaf(Transform gate, int side, Material oak, Material iron, Material brass)
    {
        var hinge = Child(side < 0 ? "Left oak leaf" : "Right oak leaf",gate,new Vector3(side*1.59f,0,.17f));
        for (int i = 0; i < 6; i++)
        {
            float across = i*.26f+.13f;
            float height = 2.62f+across*.47f;
            Box(hinge,"Oak board",new Vector3(-side*across,height/2,0),new Vector3(.257f,height,.11f),oak);
        }
        for (int i = 0; i < 2; i++)
            Box(hinge,"Wrought iron hinge strap",new Vector3(-side*.66f,.71f+i*1.44f,.07f),new Vector3(1.27f,.068f,.028f),iron);
        Box(hinge,"Brass pull",new Vector3(-side*1.41f,1.21f,.09f),new Vector3(.075f,.20f,.075f),brass);
        return hinge;
    }

    public void SetLibraryOpen(bool open)
    {
        if (libraryFacade)
        {
            libraryFacade.SetOpen(open);
            return;
        }
        leftDoor.localRotation = Quaternion.Euler(0,open ? 99 : 0,0);
        rightDoor.localRotation = Quaternion.Euler(0,open ? -99 : 0,0);
        foreach (var lamp in lamps) lamp.enabled = open;
        lanternGlass.SetColor("_BaseColor",open ? new Color(1f,.67f,.29f) : new Color(.30f,.22f,.15f));
        lanternGlass.SetColor("_EmissionColor",open ? new Color(1f,.40f,.10f)*1.7f : Color.black);
        lanternGlass.EnableKeyword("_EMISSION");
    }

    // Both wheels share a mesh. These surface details never enter interaction or navigation queries.
    Mesh CartWheel()
    {
        var vertices=new List<Vector3>();
        var uv=new List<Vector2>();
        var groups=new[]{new List<int>(),new List<int>()};
        void Face(int slot,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
        {
            int start=vertices.Count;
            vertices.AddRange(new[]{a,b,c,d});
            float w=Vector3.Distance(a,b), h=Vector3.Distance(b,c);
            uv.AddRange(new[]{Vector2.zero,new Vector2(w,0),new Vector2(w,h),new Vector2(0,h)});
            bool forward=Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0;
            foreach(int i in forward ? new[]{0,1,2,0,2,3} : new[]{0,2,1,0,3,2}) groups[slot].Add(start+i);
        }
        void Segment(int material,float a,float b,float inner,float outer,float half)
        {
            var u=new Vector3(0,Mathf.Cos(a),Mathf.Sin(a));
            var v=new Vector3(0,Mathf.Cos(b),Mathf.Sin(b));
            var x=Vector3.right*half;
            foreach(var offset in new[]{x,-x})
                Face(material,u*inner+offset,u*outer+offset,v*outer+offset,v*inner+offset,offset);
            Face(material,u*outer-x,u*outer+x,v*outer+x,v*outer-x,u+v);
            Face(material,u*inner-x,u*inner+x,v*inner+x,v*inner-x,-u-v);
            if(material==0 && inner<.1f)
            {
                Face(0,u*inner-x,u*outer-x,u*outer+x,u*inner+x,u-v);
                Face(0,v*inner-x,v*outer-x,v*outer+x,v*inner+x,v-u);
            }
        }
        for(int j=0;j<32;j++)
        {
            float a=j*Mathf.PI/16, b=(j+1)*Mathf.PI/16;
            Segment(0,a,b,.235f,.282f,.04f);
            Segment(1,a,b,.282f,.297f,.041f);
            if(j%4==0) Segment(0,a-.062f,a+.062f,.052f,.241f,.02f);
        }
        var wheel=new Mesh{name="Arcade cart wheel",subMeshCount=2};
        wheel.SetVertices(vertices); wheel.SetUVs(0,uv);
        for(int i=0;i<2;i++) wheel.SetTriangles(groups[i],i);
        wheel.RecalculateNormals();wheel.RecalculateTangents();wheel.RecalculateBounds();
        localAssets.Add(wheel);
        return wheel;
    }

    static Vector3 OnWalkway(Vector3 point,float radius) =>
        NavMesh.SamplePosition(point,out var hit,radius,NavMesh.AllAreas) ? hit.position : point;

    static Transform Child(string name, Transform parent, Vector3 position)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent,false);
        child.localPosition = position;
        return child;
    }

    Material Material(string name, Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        var material = new Material(shader) {name = name, color = color};
        material.SetFloat("_Smoothness",.19f);
        localAssets.Add(material);
        return material;
    }

    static Transform Primitive(Transform parent,string name,PrimitiveType type,Vector3 location,Vector3 size,Material material,bool solid)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent,false);
        part.transform.localPosition = location;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!solid) part.GetComponent<Collider>().enabled = false;
        return part.transform;
    }

    static Transform Box(Transform parent,string name,Vector3 location,Vector3 size,Material material,bool solid = false) =>
        Primitive(parent,name,PrimitiveType.Cube,location,size,material,solid);

    static void Cylinder(Transform parent,string name,Vector3 location,Vector3 size,Quaternion rotation,Material material) =>
        Primitive(parent,name,PrimitiveType.Cylinder,location,size,material,false).localRotation = rotation;

    static Transform Stroke(Transform parent,string name,Vector3 from,Vector3 to,float width,Material material,float depth = .021f)
    {
        var line = Box(parent,name,(from+to)*.5f,new Vector3(Vector3.Distance(from,to),width,depth),material);
        Vector3 delta = to-from;
        line.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        return line;
    }

    static void Mark(Transform parent,Vector3 center,float scale,Material pigment,bool mirrored = false)
    {
        float s = mirrored ? -scale : scale;
        Stroke(parent,"Trail carving",center+new Vector3(-.5f*s,.5f*scale,0),center+new Vector3(.48f*s,0,0),.018f,pigment);
        Stroke(parent,"Trail carving",center+new Vector3(.48f*s,0,0),center+new Vector3(-.5f*s,-.5f*scale,0),.018f,pigment);
        Stroke(parent,"Trail carving",center+new Vector3(-.64f*s,0,0),center+new Vector3(.48f*s,0,0),.018f,pigment);
    }

    static Light Lamp(Transform parent,string name,Vector3 point,float intensity,float range)
    {
        var light = Child(name,parent,point).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f,.59f,.26f);
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    static void PoseVillager(GameObject prefab, Transform parent, Vector3 point, Vector3 rotation,
        int index, Material paper, Material ink, Material wood)
    {
        var model = Instantiate(prefab, parent, false);
        model.name = "Villager body " + (index+1);
        foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        model.transform.localPosition = point;
        model.transform.localRotation = Quaternion.Euler(rotation);
        var bones = model.GetComponentsInChildren<Transform>(true)
            .Where(bone => bone.name.StartsWith("DEF-"))
            .GroupBy(bone => bone.name).ToDictionary(group => group.Key, group => group.First());
        float spread = index == 1 ? .85f : .40f;
        foreach (string side in new[] { ".L", ".R" })
        {
            float sign = side == ".L" ? -1 : 1;
            Aim("upper_arm", "forearm", new Vector3(sign*spread,-.78f,.18f));
            Aim("forearm", "hand", new Vector3(sign*(index == 2 ? -.58f : .30f),-.68f,.36f));
            Aim("thigh", "shin", new Vector3(sign*.18f,-.91f,index == 0 ? .10f : .26f));
            Aim("shin", "foot", new Vector3(sign*.08f,-.96f,index == 1 ? -.38f : .12f));

            void Aim(string upper, string lower, Vector3 direction)
            {
                if (bones.TryGetValue("DEF-"+upper+side,out var start) &&
                    bones.TryGetValue("DEF-"+lower+side,out var end))
                    start.rotation = Quaternion.FromToRotation(end.position-start.position,
                        model.transform.TransformDirection(direction))*start.rotation;
            }
        }
        if (bones.TryGetValue("DEF-spine",out var waist))
        {
            var tag = Box(waist, "Numbered belt tag", Vector3.zero, new Vector3(.08f,.11f,.02f),paper);
            tag.SetParent(parent,true);
            tag.position = waist.position + Vector3.up*.19f;
            tag.rotation = Quaternion.Euler(90, 22*index, 0);
            tag.localScale = new Vector3(.085f,.13f,.017f);
            for (int i = 0; i <= index; i++)
                Box(tag.parent,"Tag tally stroke",tag.localPosition + new Vector3((i-index*.5f)*.016f,.010f,0),
                    new Vector3(.008f,.004f,.064f),ink);
        }
        if (index == 0 && bones.TryGetValue("DEF-hand.L",out var hand))
        {
            var token = CylinderToken(hand.position - parent.position + Vector3.up*.028f);
            token.localRotation = Quaternion.identity;
        }

        Transform CylinderToken(Vector3 tokenPoint) =>
            Primitive(parent,"Village wrist token",PrimitiveType.Cylinder,tokenPoint,new Vector3(.11f,.015f,.11f),wood,false);
    }

    void OnDestroy()
    {
        foreach (var asset in localAssets) Destroy(asset);
    }
}
