param([string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent), [string]$Report='rules-standalone.json')
$ErrorActionPreference='Stop'
$folder=Join-Path $ProjectRoot ('reports/InspectorMap_v2/standalone-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $folder | Out-Null
$dll=Join-Path $folder 'SoulShift.MapEffects.dll'
$files=Get-ChildItem (Join-Path $ProjectRoot 'Assets/_Project/Scripts/MapEffects') -Filter '*.cs'
Add-Type -Path $files.FullName -OutputAssembly $dll
[System.Reflection.Assembly]::LoadFrom($dll) | Out-Null
$nunit=(Get-ChildItem (Join-Path $ProjectRoot 'Library/PackageCache') -Recurse -Filter 'nunit.framework.dll' | Select-Object -First 1).FullName
if (-not $nunit) { throw 'Unity NUnit package must be resolved first.' }
[System.Reflection.Assembly]::LoadFrom($nunit) | Out-Null
Add-Type -Path (Join-Path $ProjectRoot 'Assets/_Project/Scripts/MapEffects/Tests/Editor/InspectorPlateRulesTests.cs') -ReferencedAssemblies @($dll,$nunit,'System.Collections','System.Linq','System.Runtime','System.Reflection','mscorlib')
$suite=[SoulShift.MapEffects.Tests.InspectorPlateRulesTests]::new()
$results=@()
foreach ($method in $suite.GetType().GetMethods()) {
 $cases=@($method.GetCustomAttributes([NUnit.Framework.TestCaseAttribute],$true))
 if ($cases.Count -eq 0 -and $method.GetCustomAttributes([NUnit.Framework.TestAttribute],$true).Count -eq 0) { continue }
 $arguments=if($cases.Count -gt 0){@($cases|ForEach-Object{[PSCustomObject]@{Values=$_.Arguments}})}else{@([PSCustomObject]@{Values=[object[]]@()})}
 foreach($case in $arguments) {
  $failure=$null
  try { $suite.Create(); $method.Invoke($suite,[object[]]$case.Values)|Out-Null }
  catch { $failure=$_.Exception.GetBaseException().Message }
  $results += [PSCustomObject]@{test=$method.Name;arguments=@($case.Values);passed=($null -eq $failure);failure=$failure}
 }
}
$reportData=[ordered]@{runner='Same NUnit methods, pure MapEffects logic only';passed=@($results|Where-Object passed).Count;failed=@($results|Where-Object{-not $_.passed}).Count;tests=$results}
$reportData|ConvertTo-Json -Depth 7|Set-Content (Join-Path $ProjectRoot ('reports/InspectorMap_v2/'+$Report)) -Encoding utf8
$results|Select-Object test,passed,failure|Format-Table -AutoSize|Out-String|Write-Output
Write-Output "Passed=$($reportData.passed) Failed=$($reportData.failed)"
if($reportData.failed -gt 0){exit 1}
