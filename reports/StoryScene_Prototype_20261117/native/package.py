from pathlib import Path
import json, zipfile, shutil

OUT=Path(__file__).resolve().parent.parent
paths=[OUT/name for name in ['StoryPreview.html','README_KO.md','StoryScenes.json','StoryScript_KO.md','AssetAudit.json','AssetAudit_320.json','NativeAssetsManifest.json','GenerationPrompts_320.json','GenerationPrompts_Complete_320.json','GenerationPrompts_Ending_320.json','RenderVerification_320.json','Verification.json','ENDING_REVISION_PLAN.md','README_StoryComplete.md']]
paths.extend(sorted((OUT/'assets_320').glob('*.png')))
paths.extend(sorted((OUT/'Preview_StoryEnding_Revised_320').glob('*')))
paths.extend(p for p in sorted((OUT/'native').glob('*')) if p.is_file())
paths.append(OUT/'Legacy_Ending_v1/StoryScenes.json')
assert all(p.exists() and p.stat().st_size>0 for p in paths)
target=OUT/'SoulShift_CompleteStory_320.zip'
with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED) as z:
    for p in paths:z.write(p,p.relative_to(OUT))
with zipfile.ZipFile(target) as z:
    assert z.testzip() is None
    count=len(z.namelist())
old=OUT/'SoulShift_StoryScene_Prototype.zip'
backup=OUT/'Legacy_640/SoulShift_StoryScene_Prototype.zip'
if old.exists() and not backup.exists():shutil.copy2(old,backup)
shutil.copy2(target,old)
shutil.copy2(target,OUT/'SoulShift_StoryScene_320.zip')
ending_paths=[OUT/name for name in ['ENDING_REVISION_PLAN.md','StoryScript_KO.md','StoryScenes.json','StoryPreview.html','README_KO.md','RenderVerification_320.json','Verification.json']]
ending_paths.extend(p for p in sorted((OUT/'Preview_StoryEnding_Revised_320').glob('*')) if p.name[:2] in ['12','13','14','15','16'] or p.name=='Ending_5_Cuts.png')
ending_paths.extend(p for p in sorted((OUT/'assets_320').glob('*')) if p.stem.startswith(('midCaptives','midRelease','midAltar','mageSmall','golemSmall','assassinSmall')))
ending_target=OUT/'Ending_Revised_320.zip'
ending_temp=OUT/'Ending_Revised_320.build.zip'
with zipfile.ZipFile(ending_temp,'w',zipfile.ZIP_DEFLATED) as z:
    for p in ending_paths:z.write(p,p.relative_to(OUT))
ending_temp.replace(ending_target)
print(json.dumps({'zip':str(target),'files':count,'bytes':target.stat().st_size,'legacyLinkUpdated':True}))
