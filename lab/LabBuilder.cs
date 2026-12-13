using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SmartSelection.Lab
{
    // Temporary fixture builder, excluded from normal releases. It only edits a copied seed.
    [HarmonyPatch(typeof(MainMenu), "OnSpawn")]
    internal static class LabMenuPatch
    {
        private static void Postfix(MainMenu __instance)
        {
            if (File.Exists(LabBuilder.Seed) && !File.Exists(LabBuilder.Output))
                __instance.gameObject.AddComponent<LabLauncher>();
        }
    }
    internal sealed class LabLauncher : MonoBehaviour
    {
        float started;
        void Start() { started = Time.realtimeSinceStartup; }
        void Update()
        {
            if (Time.realtimeSinceStartup - started < 8) return;
            enabled = false;
            SaveLoader.SetActiveSaveFilePath(LabBuilder.Seed);
            LoadingOverlay.Load(SaveLoader.LoadScene);
        }
    }
    [HarmonyPatch(typeof(Game), "OnSpawn")]
    internal static class LabGamePatch
    {
        private static void Postfix(Game __instance)
        {
            if (string.Equals(SaveLoader.GetActiveSaveFilePath(), LabBuilder.Seed, StringComparison.OrdinalIgnoreCase))
                __instance.gameObject.AddComponent<LabBuilder>();
        }
    }
    internal sealed class LabBuilder : MonoBehaviour
    {
        internal const string Folder = @"C:\Users\WIN\Documents\Codex\2026-12-12\SmartSelection\artifacts\blackbox-lab";
        internal const string Seed = Folder + @"\SS-Lab-Seed.sav";
        internal const string Output = Folder + @"\SmartSelection-Lab.sav";
        float next;
        int stage, ox, oy;
        readonly List<GameObject> plants = new List<GameObject>();
        readonly List<GameObject> dirty = new List<GameObject>();
        readonly List<string> log = new List<string>();
        int Cell(int x,int y) => Grid.XYToCell(ox+x,oy+y);
        void Start() { next = Time.realtimeSinceStartup + 6; }
        void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            try
            {
                if (stage == 0) ClearArea();
                else if (stage == 1) Populate();
                else if (stage == 2) Finish();
                else { enabled = false; return; }
                stage++; next = Time.realtimeSinceStartup + 4;
            }
            catch (Exception e) { File.WriteAllText(Folder + @"\builder-error.txt",e.ToString()); enabled=false; SpeedControlScreen.Instance.Pause(); }
        }
        void Element(int x,int y,SimHashes element,float mass=1000)
        {
            SimMessages.ReplaceElement(Cell(x,y),element,CellEventLogger.Instance.SandBoxTool,mass,296.15f,byte.MaxValue,0);
        }
        void ClearArea()
        {
            var world = ClusterManager.Instance.activeWorld;
            ox = world.WorldOffset.x + 12; oy = world.WorldOffset.y + world.Height / 2 + 10;
            log.Add("Origin="+ox+","+oy+"; width=70 height=49");
            var info = SaveLoader.Instance.GameInfo;
            info.colonyGuid = Guid.NewGuid();
            info.baseName = "SmartSelection 实验室";
            AccessTools.Property(typeof(SaveLoader), "GameInfo").SetValue(SaveLoader.Instance, info, null);
            SaveGame.Instance.SetBaseName("SmartSelection 实验室");
            SaveGame.Instance.sandboxEnabled = true;
            var remove=new HashSet<GameObject>();
            for(int y=0;y<49;y++)for(int x=0;x<70;x++)for(int layer=0;layer<(int)ObjectLayer.NumLayers;layer++)
            {
                var obj=Grid.Objects[Cell(x,y),layer];
                if(obj!=null && obj.GetComponent<MinionIdentity>()==null)remove.Add(obj);
            }
            foreach(var obj in remove)Util.KDestroyGameObject(obj);            for(int y=0;y<49;y++) for(int x=0;x<70;x++)
            {
                bool wall=x==0||x==69||y==0||y==48 || (y%12==0 && x>2);
                Element(x,y,wall?SimHashes.Granite:SimHashes.Oxygen,wall?1000:2);
                Grid.Visible[Cell(x,y)]=byte.MaxValue;
                Grid.Reveal(Cell(x,y),byte.MaxValue,true);
            }
            for(int x=49;x<=63;x++)Element(x,16,SimHashes.Dirt);
            SpeedControlScreen.Instance.Unpause(false);
        }
        GameObject Spawn(string id,int x,int y)
        {
            var prefab=Assets.TryGetPrefab(new Tag(id));
            if(prefab==null){ log.Add("MISSING "+id); return null; }
            var building=prefab.GetComponent<Building>();
            GameObject go;
            if(building!=null) go=building.Def.Build(Cell(x,y),Orientation.Neutral,null,building.Def.DefaultElements(),296.15f,false);
            else
            {
                var anim=prefab.GetComponent<KBatchedAnimController>();
                var layer=anim!=null?anim.sceneLayer:Grid.SceneLayer.Creatures;
                go=GameUtil.KInstantiate(prefab,Grid.CellToPosCBC(Cell(x,y),layer),layer);
                if(prefab.GetComponent<Pickupable>()!=null && !prefab.HasTag(GameTags.Creature))go.transform.position+=Vector3.up/3f;
                var pe=go.GetComponent<PrimaryElement>();
                if(pe!=null && go.GetComponent<ElementChunk>()!=null){pe.Mass=100;pe.Temperature=296.15f;}
                go.SetActive(true);
            }
            log.Add(id+" @ "+x+","+y);
            return go;
        }
        void Populate()
        {
            // Top row: A mineral mosaic, B loose items, C mixed plants.
            for(int y=38;y<=42;y++) for(int x=6;x<=20;x++) Element(x,y,(x+y)%3==0?SimHashes.SandStone:(x+y)%3==1?SimHashes.Granite:SimHashes.IgneousRock);
            for(int i=0;i<9;i++) dirty.Add(Spawn(i%3==0?"SandStone":i%3==1?"Granite":"IgneousRock",26+i*2,37));
            dirty.Add(Spawn("SandStone",27,37)); dirty.Add(Spawn("Granite",27,37));
            for(int i=0;i<6;i++) plants.Add(Spawn(i%2==0?"BasicSingleHarvestPlant":"PrickleFlower",49+i*3,37));
            // Second row: D buildings/relics/tiles, E liquids, F tall silhouettes.
            for(int i=0;i<6;i++) Spawn(i%2==0?"StorageLocker":"Ladder",6+i*3,25);
            Spawn("SetLocker",25,25); Spawn("SetLocker",28,25); Spawn("PropGravitasSmallSeedLocker",31,25);
            for(int i=0;i<6;i++) Spawn(i%2==0?"Tile":"MeshTile",35+i*2,25);
            for(int x=49;x<=54;x++) Element(x,25,SimHashes.Water,5);
            for(int x=58;x<=63;x++) Element(x,25,SimHashes.DirtyWater,5);
            for(int y=25;y<=27;y++) {Element(48,y,SimHashes.Granite);Element(55,y,SimHashes.Granite);Element(57,y,SimHashes.Granite);Element(64,y,SimHashes.Granite);}
            // Third row: G critters, H migration destination space, I isolated plants.
            for(int i=0;i<6;i++) Spawn(i%2==0?"Hatch":"Drecko",7+i*3,13);
            for(int y=13;y<18;y++){Element(5,y,SimHashes.Granite);Element(25,y,SimHashes.Granite);}
            for(int i=0;i<4;i++) plants.Add(Spawn(i%2==0?"BasicSingleHarvestPlant":"PrickleFlower",51+i*3,17));
            for(int x=49;x<=63;x++)Element(x,16,SimHashes.Dirt);
            Spawn("ColdBreather",42,13); Spawn("Oxyfern",46,13);
            // Bottom row J: separated equal-looking pipes carrying different contents.
            for(int x=6;x<=20;x++){Spawn("LiquidConduit",x,3);Spawn("InsulatedLiquidConduit",x,6);Spawn("GasConduit",x,9);}
            for(int x=27;x<=40;x++){Spawn("Wire",x,3);Spawn("HighWattageWire",x,6);}
            for(int x=48;x<=62;x++)Spawn("SolidConduit",x,3);
            // Real utility connections, not merely adjacent unconnected prefabs.
            Connect(Game.Instance.liquidConduitSystem,6,20,3);
            Connect(Game.Instance.liquidConduitSystem,6,20,6);
            Connect(Game.Instance.gasConduitSystem,6,20,9);
            Connect(Game.Instance.electricalConduitSystem,27,40,3);
            Connect(Game.Instance.electricalConduitSystem,27,40,6);
            Connect(Game.Instance.solidConduitSystem,48,62,3);
            Spawn("LiquidConduit",23,3); // Deliberately empty reference.
            // Persistent powered lamps for crop health and clear preview images.
            foreach(int floor in new[]{12,36})
            {
                Spawn("Battery",65,floor+1)?.GetComponent<Battery>()?.AddEnergy(40000);
                foreach(int x in new[]{50,56,62})Spawn("FloorLamp",x,floor+1);
                for(int x=49;x<=66;x++)Spawn("Wire",x,floor+1);
                Connect(Game.Instance.electricalConduitSystem,49,66,floor+1);
            }
            // Ladder shaft and one accessible crop pair; island crops stay inaccessible.
            for(int y=1;y<47;y++) Spawn("Ladder",2,y);
            foreach(var minion in Components.LiveMinionIdentities.Items)
                minion.transform.SetPosition(Grid.CellToPosCBC(Cell(3,37),Grid.SceneLayer.Move));
            foreach(var plant in plants)
            {
                if(plant==null)continue;
                plant.GetComponent<HarvestDesignatable>()?.SetHarvestWhenReady(false);
                var grow=plant.GetComponent<Growing>();
                if(grow!=null){var amount=AccessTools.Field(typeof(Growing),"maturity").GetValue(grow) as Klei.AI.AmountInstance; amount?.SetValue(amount.GetMax());}
            }
        }
        void Connect(IUtilityNetworkMgr manager,int first,int last,int y)
        {
            for(int x=first;x<=last;x++)manager.SetConnections((x>first?UtilityConnections.Left:0)|(x<last?UtilityConnections.Right:0),Cell(x,y),true);
        }
        void Finish()
        {
            for(int x=6;x<=20;x++)
            {
                SimHashes liquid=x<11?SimHashes.Water:x<16?SimHashes.DirtyWater:SimHashes.CrudeOil;
                Game.Instance.liquidConduitFlow.AddElement(Cell(x,3),liquid,5,296.15f,byte.MaxValue,0);
                Game.Instance.liquidConduitFlow.AddElement(Cell(x,6),liquid,5,296.15f,byte.MaxValue,0);
                Game.Instance.gasConduitFlow.AddElement(Cell(x,9),x<13?SimHashes.Oxygen:SimHashes.CarbonDioxide,.5f,296.15f,byte.MaxValue,0);
            }
            for(int x=48;x<=62;x++)
            {
                var cargo=Spawn(x<55?"SandStone":"Granite",x,3);
                if(cargo!=null)Game.Instance.solidConduitFlow.AddPickupable(Cell(x,3),cargo.GetComponent<Pickupable>());
            }
            var counts=new Dictionary<SimHashes,int>();
            for(int y=38;y<=42;y++)for(int x=6;x<=20;x++){var id=Grid.Element[Cell(x,y)].id;if(!counts.ContainsKey(id))counts[id]=0;counts[id]++;}
            foreach(var pair in counts)log.Add("AUDIT mineral "+pair.Key+"="+pair.Value);
            foreach(var plant in plants)if(plant!=null)log.Add("AUDIT plant "+plant.PrefabID()+" grown="+plant.GetComponent<Growing>()?.IsGrown());
            for(int x=6;x<=20;x++)log.Add("AUDIT liquid "+x+"="+Game.Instance.liquidConduitFlow.GetContents(Cell(x,3)).element);
            foreach(var go in dirty) if(go!=null)go.GetComponent<PrimaryElement>()?.AddDisease(Db.Get().Diseases.GetIndex("FoodPoisoning"),10000,"SmartSelection lab");
            SpeedControlScreen.Instance.Pause(false);
            CameraController.Instance.SetTargetPos(new Vector3(ox+35,oy+29,CameraController.Instance.transform.position.z),25,false);
            CameraController.Instance.SetPosition(new Vector3(ox+35,oy+29,CameraController.Instance.transform.position.z));
            File.WriteAllLines(Folder+@"\fixtures.txt",log);
            if(plants.FindAll(p=>p!=null).Count!=10)throw new Exception("Expected 10 live crop fixtures");
            SaveLoader.Instance.Save(Output,false,false);
            File.WriteAllText(Folder+@"\builder-complete.txt",System.DateTime.Now.ToString("s"));
            Debug.Log("[SmartSelectionLab] saved "+Output);
        }
    }
}





