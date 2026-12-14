using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TomorinTrial
{
    [System.Serializable]
    public sealed partial class TrialWorld
    {
        public static readonly Vector3 PierStart=new(0,3.2f,-21);
        public static readonly Vector3 BasinCenter=new(0,0,35.5f);
        public const float BasinRadius=20.5f;
        public Material Stone,DarkStone,DarkWood,Crimson,Gold,Steel,Armor,Glow,RedGlow,Water;
        [field: SerializeField] public Transform Root { get; private set; }
        [field: SerializeField] public GameObject Gate { get; private set; }
        [field: SerializeField] public GameObject ArenaEntrance { get; private set; }
        [SerializeField] float championArenaHalfWidth=ChampionArenaHalfExtent;
        readonly List<Object> owned=new List<Object>();
        readonly System.Random random=new System.Random(316);
        Mesh cragMesh;
        Shader surfaceShader,skyShader;

        public void Build(Transform parent,Shader surface,Shader skySource,TrialLevel level=TrialLevel.BigFish)
        {
            surfaceShader=surface;skyShader=skySource;
            Root=new GameObject("落潮庭 · Falling Tide").transform;Root.SetParent(parent,false);
            Stone=Material("Rainwashed basalt",new Color(.29f,.33f,.35f),.09f,.42f,true);
            DarkStone=Material("Black slate",new Color(.075f,.11f,.13f),.12f,.4f,true);
            DarkWood=Material("Charred cedar",new Color(.065f,.040f,.036f),.05f,.25f,true);
            Crimson=Material("Vermilion lacquer",new Color(.57f,.105f,.052f),.18f,.5f,true);
            Gold=Material("Antique brass",new Color(.52f,.32f,.12f),.7f,.65f);
            Steel=Material("Folded steel",new Color(.56f,.66f,.73f),.85f,.82f);
            Armor=Material("Obsidian lamellar",new Color(.075f,.09f,.11f),.65f,.6f,true);
            Glow=Material("Incense gold",new Color(1,.67f,.20f),0,.2f,false,new Color(3.3f,1.5f,.32f));
            RedGlow=Material("Blood ember",new Color(.9f,.055f,.025f),0,.2f,false,new Color(3.8f,.12f,.025f));
            Water=Material("Still jade",new Color(.07f,.24f,.28f),.24f,.74f);
            if(level is TrialLevel.Anon or TrialLevel.Penguin){cragMesh=CragMesh();owned.Add(cragMesh);}
            Lighting();
            if(TrialChampionCatalog.IsChampion(level) || level==TrialLevel.Endless || level==TrialLevel.BossRush){BuildChampionArena(level);return;}
            CourtBoundary("Walkable court",BasinCenter-Vector3.up*.14f,new Vector3(44,.2f,44));
            CourtBoundary("Pier deck",new Vector3(0,PierStart.y-.14f,-6),new Vector3(32,.2f,44));
            // The rim follows the Blender pier. Camera sweeps can cross the low rail.
            (float z,float x,float halfWidth)[] path={
                (-27,0,5.6f),(-19,0,5.6f),(-13,-3.5f,4.2f),(-7,-5,5.7f),(-2,-2,4),
                (4,4,5.8f),(9,4,4.8f),(13,1,3.8f),(16,0,3.35f)};
            for(int side=-1;side<=1;side+=2)
            for(int i=1;i<path.Length;i++)
            {
                var a=path[i-1];var b=path[i];
                var p=new Vector3(a.x+side*a.halfWidth,3,a.z);
                var q=new Vector3(b.x+side*b.halfWidth,3,b.z);
                var rail=CourtBoundary("Pier edge",(p+q)*.5f,new Vector3(.38f,8,Vector3.Distance(p,q)+.25f));
                rail.rotation=Quaternion.LookRotation(q-p);rail.gameObject.layer=ArenaBoundaryLayer;
            }
            CourtBoundary("Landing",new Vector3(0,3,-27),new Vector3(11.6f,8,.45f));
            Gate=new GameObject("Open water");Gate.transform.SetParent(Root,false);Gate.SetActive(false);
            ArenaEntrance=new GameObject("斗场封门");ArenaEntrance.transform.SetParent(Root,false);
            for(int i=0;i<64;i++)
            {
                float angle=i*360f/64,radians=angle*Mathf.Deg2Rad;
                var rail=CourtBoundary("Altar edge",BasinCenter+new Vector3(Mathf.Sin(radians)*BasinRadius,3,Mathf.Cos(radians)*BasinRadius),new Vector3(2.08f,10,.34f));
                rail.localRotation=Quaternion.Euler(0,angle,0);
                rail.gameObject.layer=0;
                if(i is >=30 and <=34)
                {
                    rail.SetParent(ArenaEntrance.transform,true);
                }
            }
            ArenaEntrance.SetActive(false);
            BatchStaticGeometry();
            ImportCourt("FallingTide");
            BuildBasin();
            AddCourtColliders();
        }

        void AddCourtColliders()
        {
            foreach(var mesh in Root.GetComponentsInChildren<MeshFilter>())
            {
                string id=mesh.name;
                if(id is "Cliff" or "BridgeFoot" or "Beacon" ||
                    id.StartsWith("Pier") || id.StartsWith("Bark") || id.StartsWith("Garden") ||
                    id.StartsWith("Sanctuary") && !id.EndsWith("_Light"))
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh.sharedMesh;
            }
        }

        public void BuildBasin()
        {
            var basin=Object.Instantiate(Resources.Load<GameObject>("Trial/Models/DrownedObservatory"),Root);
            basin.transform.SetPositionAndRotation(BasinCenter,Quaternion.Euler(0,180,0));
            basin.transform.localScale=new Vector3(2.1f,1.48f,2.1f);
            CourtBoundary("Lake bed",BasinCenter-Vector3.up*8.1f,new Vector3(44,.2f,44));
            var court=Root.Find("FallingTide(Clone)");
            foreach(Transform piece in court)
            {
                if((piece.name.StartsWith("Bark") || piece.name.StartsWith("Leaves")) && piece.name[^1]<='6')piece.position+=Vector3.up*1.75f;
                if(piece.name is "Bark7" or "Leaves7")piece.position+=new Vector3(-8,3,-2);
                if(piece.name is "Bark8" or "Leaves8")piece.position+=new Vector3(12,5,1);
                if(piece.name is "Bark9" or "Leaves9")piece.position+=new Vector3(-14,5,6);
                if(piece.name is "Garden2" or "Garden3")piece.position+=Vector3.down*2;
                if(piece.name.Contains("North"))piece.position+=Vector3.forward*17;
            }
            var rock=court.Find("Karst").GetComponent<MeshRenderer>().sharedMaterial;
            var light=court.Find("Lanterns_Light").GetComponent<MeshRenderer>().sharedMaterial;
            foreach(var r in basin.GetComponentsInChildren<MeshRenderer>())
            {
                if(r.name=="MoonLight")r.transform.localScale=new Vector3(1,2.1f/1.48f,1);
                bool lit=r.name is "MoonLight" or "Beacon";
                r.sharedMaterial=lit?light:rock;
                if(lit)r.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        void ImportCourt(string model)
        {
            // Keep the imported sections separate for frustum culling and GPU-only mesh data.
            var court=Object.Instantiate(Resources.Load<GameObject>("Trial/Models/"+model),Root);
            court.transform.localRotation=Quaternion.Euler(0,180,0);
            var shader=Resources.Load<Shader>("Trial/TideCourt");
            Material Finish(string source)
            {
                var material=new Material(shader){name=source};
                material.SetTexture("_Grain",Stone.GetTexture("_BaseMap"));
                material.SetTexture("_Detail",Resources.Load<Texture2D>("Trial/Court/"+source+"_diff_2k"));
                material.SetTexture("_Relief",Resources.Load<Texture2D>("Trial/Court/"+source+"_nor_gl_2k"));
                owned.Add(material);return material;
            }
            var rock=Finish("rock_boulder_dry");
            var timber=Finish("weathered_brown_planks");
            var bark=Finish("bark_brown_02");
            var lantern=new Material(rock){name="Lantern paper"};lantern.SetFloat("_Lantern",3.5f);
            var leaves=Resources.Load<Material>("Trial/Court/Autumn");
            owned.Add(lantern);
            foreach(var renderer in court.GetComponentsInChildren<MeshRenderer>())
            {
                string id=renderer.name;
                if(model=="FallingTide" && id is "Bell" or "Ring" or "Ring_Light" or "Mandala" or "Fallen" or "Threshold" or "Threshold_Light")
                {
                    if(Application.isPlaying)Object.Destroy(renderer.gameObject);else Object.DestroyImmediate(renderer.gameObject);
                    continue;
                }
                if(model=="FallingTide" && id.StartsWith("Pier",System.StringComparison.Ordinal))
                    renderer.transform.position+=Vector3.up*PierStart.y;
                bool temple=id.StartsWith("Sanctuary",System.StringComparison.Ordinal);
                bool lit=id.EndsWith("_Light",System.StringComparison.Ordinal);
                renderer.sharedMaterial=lit?lantern:
                    id.StartsWith("Leaves",System.StringComparison.Ordinal)?leaves:
                    id.StartsWith("Bark",System.StringComparison.Ordinal)?bark:
                    id.StartsWith("Pier",System.StringComparison.Ordinal) || temple || id=="Threshold"?timber:
                    rock;
                if(id=="Lake")
                {
                    renderer.gameObject.layer=4;
                    if(model=="FallingTide")renderer.transform.position+=Vector3.up*.50f;
                    renderer.transform.rotation=Quaternion.identity;
                    renderer.sharedMaterial=Resources.Load<Material>("Trial/Court/MoonlitLake");
                    renderer.GetComponent<MeshFilter>().sharedMesh=Resources.Load<Mesh>("Trial/Court/Reservoir");
                    renderer.gameObject.AddComponent<TrialLake>();
                }
                if(lit || temple || id is "Karst" or "Mandala" or "Fallen" or "Lake" or "Bell" or "Lanterns" or "Ring")
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        Transform CourtBoundary(string label,Vector3 point,Vector3 size)
        {
            var wall=new GameObject(label).AddComponent<BoxCollider>();
            wall.transform.SetParent(Root,false);wall.transform.localPosition=point;wall.size=size;return wall.transform;
        }

        Material Material(string label,Color color,float metallic,float smooth,bool texture=false,Color? emission=null)
        {
            var m=new Material(surfaceShader){name=label};
            m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);
            if(texture)
            {
                var t=new Texture2D(64,64,TextureFormat.RGBA32,true){name=label+" original noise",wrapMode=TextureWrapMode.Repeat};
                var pixels=new Color[4096];
                for(int y=0;y<64;y++)for(int x=0;x<64;x++)
                {
                    float n=.7f+Mathf.PerlinNoise(x*.19f,y*.19f)*.4f+(float)random.NextDouble()*.12f;
                    if((x+y*3)%31==0)n*=.82f;pixels[y*64+x]=new Color(n,n,n,1);
                }
                t.SetPixels(pixels);t.Apply(true,Application.isPlaying);m.SetTexture("_BaseMap",t);m.SetTextureScale("_BaseMap",Vector2.one*2);owned.Add(t);
            }
            if(emission.HasValue){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission.Value);}
            owned.Add(m);return m;
        }

        static readonly Quaternion MoonRotation=Quaternion.Euler(49,158,0);

        void Lighting()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.53f,.61f,.69f);
            RenderSettings.ambientEquatorColor=new Color(.41f,.43f,.49f);
            RenderSettings.ambientGroundColor=new Color(.23f,.19f,.21f);
            RenderSettings.fog=true;RenderSettings.fogColor=new Color(.32f,.4f,.45f);RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.016f;
            var sky=new Material(skyShader);sky.name="Ink and mist sky";owned.Add(sky);RenderSettings.skybox=sky;
            var sun=new GameObject("Moonlight").AddComponent<Light>();sun.transform.SetParent(Root);sun.type=LightType.Directional;sun.color=new Color(1,.73f,.51f);sun.intensity=2.15f;sun.transform.rotation=MoonRotation;sun.shadows=LightShadows.Soft;
            var fill=new GameObject("Amber rim").AddComponent<Light>();fill.transform.SetParent(Root);fill.type=LightType.Directional;fill.color=new Color(.59f,.78f,1);fill.intensity=1.15f;fill.transform.rotation=Quaternion.Euler(39,-28,0);
            var volume=new GameObject("Night atmosphere").AddComponent<Volume>();volume.transform.SetParent(Root);volume.isGlobal=true;volume.priority=1;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;owned.Add(profile);
            var bloom=profile.Add<Bloom>();bloom.active=!Application.isMobilePlatform && !TrialGraphicsBudget.Performance;bloom.intensity.Override(.45f);bloom.threshold.Override(1.2f);bloom.scatter.Override(.65f);owned.Add(bloom);
            var vignette=profile.Add<Vignette>();vignette.intensity.Override(.21f);vignette.smoothness.Override(.5f);owned.Add(vignette);
            var tonemap=profile.Add<Tonemapping>();tonemap.mode.Override(TonemappingMode.ACES);owned.Add(tonemap);
            var color=profile.Add<ColorAdjustments>();color.postExposure.Override(.2f);color.contrast.Override(5);color.saturation.Override(-8);owned.Add(color);
        }

        Transform Box(string label,Vector3 p,Vector3 size,Material m,bool collide=true)
        {return Part(label,PrimitiveType.Cube,Root,p,size,m,collide);}

        void PerimeterWall(string label,Vector3 position,Vector3 size)
        {
            // Keep the wall's footprint and mesh, but close the space above it.
            const float top=16f,bottom=-1f;
            var collider=Box(label,position,size,DarkStone).GetComponent<BoxCollider>();
            collider.size=new Vector3(1,(top-bottom)/size.y,1);
            collider.center=Vector3.up*((.5f*(top+bottom)-position.y)/size.y);
        }

        public static Transform Part(string label,PrimitiveType primitive,Transform parent,Vector3 p,Vector3 size,Material material,bool collide=false)
        {
            var t=GameObject.CreatePrimitive(primitive).transform;t.name=label;t.SetParent(parent,false);t.localPosition=p;t.localScale=size;
            var renderer=t.GetComponent<Renderer>();renderer.sharedMaterial=material;
            if(!collide) {var c=t.GetComponent<Collider>();c.enabled=false;RemoveComponent(c);}
            return t;
        }

        void Ring(Vector3 center,float radius,float thickness,Material m)
        {
            var go=new GameObject("Circular inlay");go.transform.SetParent(Root,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=m;line.positionCount=129;line.widthMultiplier=thickness;line.useWorldSpace=true;line.shadowCastingMode=ShadowCastingMode.Off;
            for(int i=0;i<=128;i++){float a=i*Mathf.PI/64;line.SetPosition(i,center+new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius));}
        }

        static void RemoveComponent(Component c)
        {
            if(Application.isPlaying)Object.Destroy(c);
            else Object.DestroyImmediate(c);
        }

        public void PrepareScene()
        {
            if(terraceLights)
            {
                var copy=new Material(terraceLights);owned.Add(copy);
                foreach(var r in Root.GetComponentsInChildren<MeshRenderer>())
                    if(r.sharedMaterial==terraceLights)r.sharedMaterial=copy;
                terraceLights=copy;
            }
        }

        public void FinishSurfaces(bool inTown)
        {
            foreach(var light in Root.GetComponentsInChildren<Light>())
            {
                if(light.name is "AmberRim" or "Amber rim")light.intensity=.53f;
                if(light.name=="Moonlight"){light.transform.rotation=MoonRotation;light.intensity=2.55f;light.color=new Color(1,.82f,.66f);}
            }
            var volume=Root.GetComponentInChildren<Volume>();
            if(volume && volume.profile.TryGet<Bloom>(out var bloom))
            {
                bloom.intensity.Override(inTown?.16f:.23f);
                bloom.scatter.Override(inTown?.46f:.52f);
                if(inTown)bloom.threshold.Override(1.12f);
            }
            if(Application.isMobilePlatform)return;
            var finishes=new Dictionary<Material,Material>();
            foreach(var r in Root.GetComponentsInChildren<MeshRenderer>())
            {
                var source=r.sharedMaterial;
                if(!source || (source!=Stone && source.name is not ("Terrace · wet bluestone" or "Terrace · weathered slate" or "Terrace · worn coping" or "Terrace · patched bluestone")))continue;
                if(!finishes.TryGetValue(source,out var stone))
                {
                    stone=new Material(source);owned.Add(stone);finishes.Add(source,stone);
                    stone.SetTexture("_BaseMap",Resources.Load<Texture2D>("Trial/Court/rock_boulder_dry_diff_2k"));
                    stone.SetTextureScale("_BaseMap",Vector2.one);
                    stone.SetColor("_BaseColor",source.GetColor("_BaseColor")*1.52f);
                    stone.SetTexture("_BumpMap",Resources.Load<Texture2D>("Trial/Court/rock_boulder_dry_nor_gl_2k"));
                    stone.EnableKeyword("_NORMALMAP");stone.SetFloat("_BumpScale",.26f);
                    stone.SetFloat("_Smoothness",.44f);
                }
                r.sharedMaterial=stone;
            }
        }

        void BatchStaticGeometry()
        {
            // Keep mobile batches local so off-camera courtyard sections can be
            // culled instead of submitting the entire level for each material.
            var groups=new Dictionary<(Material material,Vector2Int cell,ShadowCastingMode shadows),List<CombineInstance>>();
            var originals=new List<MeshRenderer>();
            foreach(var renderer in Root.GetComponentsInChildren<MeshRenderer>())
            {
                if(renderer.transform.IsChildOf(Gate.transform) || renderer.transform.IsChildOf(ArenaEntrance.transform) || !renderer.enabled)continue;
                var filter=renderer.GetComponent<MeshFilter>();if(!filter || !filter.sharedMesh || filter.sharedMesh.subMeshCount!=1)continue;
                var center=Root.InverseTransformPoint(renderer.bounds.center);
                int span=Application.isMobilePlatform?12:24;
                var cell=new Vector2Int(Mathf.RoundToInt(center.x/span),Mathf.RoundToInt(center.z/span));
                // Ground slabs receive shadows but cannot cast a useful silhouette;
                // distant mountains also do not need to enter every shadow cascade.
                var shadows=renderer.bounds.max.y<.2f || renderer.name=="Distant ink peaks" || renderer.sharedMaterial==Glow?ShadowCastingMode.Off:renderer.shadowCastingMode;
                var key=(renderer.sharedMaterial,cell,shadows);
                if(!groups.TryGetValue(key,out var list)){list=new List<CombineInstance>();groups.Add(key,list);}
                list.Add(new CombineInstance{mesh=filter.sharedMesh,transform=Root.worldToLocalMatrix*renderer.transform.localToWorldMatrix});originals.Add(renderer);
            }
            foreach(var entry in groups)
            {
                var mesh=new Mesh{name="Temple batch · "+entry.Key.material.name+" · "+entry.Key.cell,indexFormat=IndexFormat.UInt16};
                int vertices=0;
                foreach(var part in entry.Value)vertices+=part.mesh.vertexCount;
                if(vertices>=65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.CombineMeshes(entry.Value.ToArray());if(Application.isPlaying)mesh.UploadMeshData(true);owned.Add(mesh);
                var go=new GameObject(mesh.name);go.transform.SetParent(Root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=entry.Key.material;renderer.shadowCastingMode=entry.Key.shadows;
            }
            foreach(var renderer in originals)
            {renderer.enabled=false;RemoveComponent(renderer.GetComponent<MeshFilter>());RemoveComponent(renderer);}
        }

        Transform MeshPart(string label,Mesh mesh,Vector3 point,Vector3 size,Material material)
        {
            var t=new GameObject(label).transform;t.SetParent(Root,false);t.localPosition=point;t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;return t;
        }

        Mesh CragMesh()
        {
            const int sides=9;var rings=new Vector3[4,sides];
            for(int j=0;j<4;j++)for(int i=0;i<sides;i++)
            {float angle=i*Mathf.PI*2/sides;float r=(j==3?.09f:j==0?.65f:.48f)*( .8f+(float)random.NextDouble()*.4f);rings[j,i]=new Vector3(Mathf.Cos(angle)*r+(j==3?.18f:0),j*.3f+(j==0?0:(float)random.NextDouble()*.12f),Mathf.Sin(angle)*r);}
            var vertices=new List<Vector3>();
            for(int j=0;j<3;j++)for(int i=0;i<sides;i++)
            {int n=(i+1)%sides;vertices.AddRange(new[]{rings[j,i],rings[j+1,i],rings[j,n],rings[j,n],rings[j+1,i],rings[j+1,n]});}
            for(int i=0;i<sides;i++)vertices.AddRange(new[]{rings[3,i],new Vector3(.18f,1.08f,0),rings[3,(i+1)%sides]});
            return FlatMesh("Original jagged mountain",vertices);
        }

        static Mesh FlatMesh(string label,List<Vector3> vertices)
        {
            var mesh=new Mesh{name=label};var triangles=new int[vertices.Count];var uv=new Vector2[vertices.Count];
            for(int i=0;i<vertices.Count;i++){triangles[i]=i;uv[i]=new Vector2(vertices[i].x,vertices[i].z);}
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.uv=uv;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        public static Transform Sword(Transform parent,Material steel,Material gold,Material light,bool enemy,TrialOutfit sword=TrialOutfit.BingYan,GameObject weaponModel=null)
        {
            string name=enemy?"Ashforged longsword":sword==TrialOutfit.BingYan?"冰焰":"初始剑";
            var root=new GameObject(name).transform;root.SetParent(parent,false);
            root.localScale=Vector3.one/Mathf.Max(.001f,parent.lossyScale.x);
            var model=weaponModel?weaponModel:!enemy && sword==TrialOutfit.BingYan?Resources.Load<GameObject>("Trial/Models/IceRelic"):null;
            if(model)
            {
                var visual=Object.Instantiate(model,root,false);
                visual.name=model.name;
            }
            else
            {
                Part("Wrapped hilt",PrimitiveType.Cylinder,root,new Vector3(0,-.06f,0),new Vector3(.044f,.13f,.044f),gold);
                Part("Tsuba",PrimitiveType.Cube,root,new Vector3(0,.10f,0),new Vector3(.22f,.04f,.09f),gold);
                Part("Tempered blade",PrimitiveType.Cube,root,new Vector3(0,.61f,0),new Vector3(.058f,1.0f,.025f),steel);
                var tip=Part("Blade point",PrimitiveType.Cube,root,new Vector3(.012f,1.12f,0),new Vector3(.034f,.10f,.018f),steel);tip.localRotation=Quaternion.Euler(0,0,-15);
                Part("Blade glint",PrimitiveType.Cube,root,new Vector3(-.028f,.61f,0),new Vector3(.006f,.99f,.026f),light);
                for(int i=0;i<5;i++){var wrap=Part("Hilt binding",PrimitiveType.Cube,root,new Vector3(0,-.16f+i*.043f,0),new Vector3(.055f,.013f,.052f),steel);wrap.localEulerAngles=new Vector3(0,0,35);}
            }
            if(!enemy)return root;
            var trailObj=new GameObject("Sword wake");trailObj.transform.SetParent(root,false);trailObj.transform.localPosition=new Vector3(0,.92f,0);
            var trail=trailObj.AddComponent<TrailRenderer>();trail.sharedMaterial=light;trail.time=.15f;trail.minVertexDistance=.05f;trail.startWidth=.5f;trail.endWidth=0;trail.emitting=false;trail.shadowCastingMode=ShadowCastingMode.Off;
            trail.startColor=new Color(1,.17f,.02f,.7f);trail.endColor=new Color(1,.5f,.1f,0);
            return root;
        }

        public static Transform SwordScabbard(Transform parent)
        {
            var model=Resources.Load<GameObject>("Trial/Models/MingShuang/MingShuangScabbard");
            if(!model)return null;
            // Drive the socket in sword space and preserve the FBX import rotation.
            var socket=new GameObject("MingShuangScabbardSocket").transform;
            socket.SetParent(parent,false);
            var sheath=Object.Instantiate(model,socket,false);
            TrialFighter.DisableShadows(sheath.transform);
            return socket;
        }

        public void Dispose(){foreach(var o in owned) if(o)Object.Destroy(o);owned.Clear();}
    }
}
