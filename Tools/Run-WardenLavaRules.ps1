param([string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference='Stop'
$runDir=Join-Path $ProjectRoot ('reports/Warden548/standalone-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $runDir|Out-Null
$dll=Join-Path $runDir 'SoulShift.WardenLava.Rules.dll'
$rules=Get-ChildItem (Join-Path $ProjectRoot 'Assets/_Project/Scripts/Core/WardenLava/Rules') -Filter '*.cs'
Add-Type -Path $rules.FullName -OutputAssembly $dll
[System.Reflection.Assembly]::LoadFrom($dll)|Out-Null
$nunit=(Get-ChildItem (Join-Path $ProjectRoot 'Library/PackageCache') -Recurse -Filter 'nunit.framework.dll'|Select-Object -First 1).FullName
if(-not $nunit){throw 'Unity NUnit package cache must be present.'}
[System.Reflection.Assembly]::LoadFrom($nunit)|Out-Null
Add-Type -Path (Join-Path $ProjectRoot 'Assets/_Project/Scripts/Core/WardenLava/Tests/Editor/LavaRulesTests.cs') -ReferencedAssemblies @($nunit,'System.Collections','System.Runtime','mscorlib')
$suite=[SoulShift.WardenLava.Tests.LavaRulesTests]::new()
$results=@()
foreach($method in $suite.GetType().GetMethods()){
 $cases=@($method.GetCustomAttributes([NUnit.Framework.TestCaseAttribute],$true))
 if($cases.Count -eq 0 -and $method.GetCustomAttributes([NUnit.Framework.TestAttribute],$true).Count -eq 0){continue}
 $arguments=if($cases.Count -gt 0){@($cases|ForEach-Object{[PSCustomObject]@{Values=$_.Arguments}})}else{@([PSCustomObject]@{Values=[object[]]@()})}
 foreach($case in $arguments){
  $failure=$null
  try{$method.Invoke($suite,[object[]]$case.Values)|Out-Null}catch{$failure=$_.Exception.InnerException.Message}
  $results+=[PSCustomObject]@{test=$method.Name;arguments=@($case.Values);passed=($null -eq $failure);failure=$failure}
 }
}
$report=[ordered]@{runner='Same NUnit test methods invoked without Unity; rules only';passed=@($results|Where-Object passed).Count;failed=@($results|Where-Object{-not $_.passed}).Count;tests=$results}
$report|ConvertTo-Json -Depth 7|Set-Content (Join-Path $ProjectRoot 'reports/Warden548/rules-standalone.json') -Encoding utf8
$results|Select-Object test,passed,failure|Format-Table -AutoSize|Out-String|Write-Output
Write-Output "Passed=$($report.passed) Failed=$($report.failed)"
if($report.failed -gt 0){exit 1}
