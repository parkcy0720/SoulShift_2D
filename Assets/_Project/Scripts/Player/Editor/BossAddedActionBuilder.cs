using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace SoulShift.Player.Editor
{
    /// <summary>새 에셋만 임포트·참조 연결. 기존 시트·Scene·Prefab은 수정하지 않는다.</summary>
    public static class BossAddedActionBuilder
    {
        private const string Root="Assets/_Project/Art/BossSkillVfx/AddedActions_v1";
        [MenuItem("Tools/SoulShift/Art/Build Added Boss Action Library")]
        public static void Build()
        {
            Import("LeapLandingImpact",256,8);
            Import("HunterMapFlash",256,6);
            Import("InputReversalMark",64,1);
            Import("HunterMapFront",256,1);
            if(!AssetDatabase.IsValidFolder(Root+"/Resources"))AssetDatabase.CreateFolder(Root,"Resources");
            var path=Root+"/Resources/BossAddedActionLibrary.asset";
            var library=AssetDatabase.LoadAssetAtPath<BossAddedActionLibrary>(path);
            if(library==null){library=ScriptableObject.CreateInstance<BossAddedActionLibrary>();AssetDatabase.CreateAsset(library,path);}
            library.leapImpact=Sprites("LeapLandingImpact");library.mapFlash=Sprites("HunterMapFlash");
            library.reversalMark=Sprites("InputReversalMark").Single();library.mapFront=Sprites("HunterMapFront").Single();
            library.hunterPortal=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets/hunter_entrance_fx.png").OfType<Sprite>().OrderBy(s=>int.Parse(s.name.Substring(s.name.LastIndexOf('_')+1))).ToArray();
            library.portalRimMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Map/BossThemes_v1/BossFieldRim.mat");
            library.leapShadow=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Map/Forest/Props/contact_shadow_small.png");
            var hunter=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Characters/Generated/FinalBossPatterns_v1/Sheets/hunter_shockwave_8dir.png").OfType<Sprite>().ToArray();
            var directions=new[]{"S","SW","W","NW","N","NE","E","SE"};
            library.hunterRaise=directions.SelectMany(d=>Enumerable.Range(1,3).Select(i=>hunter.Single(s=>s.name=="hunter_shockwave_8dir_"+d+"_"+i))).ToArray();
            EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
            Debug.Log("BOSS_ADDED_ACTION_LIBRARY_PASS: 8 landing / 6 flash / marker / front / 24 existing 8-way raised-scythe poses");
        }
        private static Sprite[] Sprites(string name)
        {
            var path=Root+"/"+name+"_v1.png";
            var all=AssetDatabase.LoadAllAssetsAtPath(path);
            var sprites=all.OfType<Sprite>().OrderBy(s=>s.name,StringComparer.Ordinal).ToArray();
            Debug.Log(name+" imported objects: "+string.Join(",",all.Select(o=>o.GetType().Name+":"+o.name)));
            if(sprites.Length==0){var single=AssetDatabase.LoadAssetAtPath<Sprite>(path);if(single!=null)return new[]{single};}
            return sprites;
        }
        private static void Import(string name,int cell,int count)
        {
            var path=Root+"/"+name+"_v1.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureShape=TextureImporterShape.Texture2D;
            importer.textureType=TextureImporterType.Sprite;importer.spritePixelsPerUnit=32;
            importer.spriteImportMode=count==1?SpriteImportMode.Single:SpriteImportMode.Multiple;
            importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
            importer.alphaIsTransparency=true;importer.maxTextureSize=4096;
            importer.isReadable=true;
            if(count>1)
            {
                var cells=new SpriteMetaData[count];
                for(var i=0;i<count;i++)cells[i]=new SpriteMetaData{name=name+"_v1_"+i.ToString("D2"),rect=new Rect(i*cell,0,cell,cell),alignment=0,pivot=new Vector2(0.5f,0.5f)};
                importer.spritesheet=cells;
            }
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;settings.spriteGenerateFallbackPhysicsShape=false;importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
