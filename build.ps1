param(
    [string]$Game,
    [string]$Compiler = 'csc.exe',
    [switch]$TestsOnly
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = (Get-Command $Compiler -CommandType Application).Source
    $out = (New-Item -ItemType Directory -Force -Path 'out').FullName
    function Invoke-ShiftCompiler([string[]]$Arguments) {
        & $csc /nologo /codepage:65001 /deterministic+ @Arguments
        if ($LASTEXITCODE -ne 0) { throw 'C# compilation failed' }
    }
    $logic = @('Seats.cs','Refresh.cs','Spawn.cs')
    Invoke-ShiftCompiler (@('/target:exe','/out:out\Checks.exe','Checks.cs') + $logic)
    & "$out\Checks.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
    if ($TestsOnly) { return }
    if (!$Game) { throw 'Use -Game with the Potato Please directory' }
    $gamePath = (Resolve-Path -LiteralPath $Game).Path
    $loader = Join-Path $gamePath 'BepInEx'
    $refs = foreach ($dir in @("$gamePath\dotnet","$loader\core")) {
        foreach ($dll in (Get-ChildItem -LiteralPath $dir -Filter *.dll -File)) {
            try { [void][Reflection.AssemblyName]::GetAssemblyName($dll.FullName) }
            catch [BadImageFormatException] { continue }
            '/r:' + $dll.FullName
        }
    }
    foreach ($lib in 'Assembly-CSharp','Unity.InputSystem','UnityEngine.CoreModule','UnityEngine.PhysicsModule','Unity.TextMeshPro','UnityEngine.UI','UnityEngine.UIModule','Il2CppSystem','Il2Cppmscorlib','Il2CppSystem.Core','com.rlabrecque.steamworks.net') {
        $refs += "/r:$loader\interop\$lib.dll"
    }
    Invoke-ShiftCompiler (@('/target:library','/nostdlib','/optimize+','/out:out\ShiftFour.dll','ShiftFour.cs') + $logic + $refs)
    $hash = (Get-FileHash -LiteralPath "$out\ShiftFour.dll" -Algorithm SHA256).Hash
    $src = [IO.File]::ReadAllText("$PSScriptRoot\Package.cs")
    $pattern = 'const string ModHash="[A-F0-9]{64}";'
    if ($src -notmatch $pattern) { throw 'Missing embedded DLL hash' }
    $src = $src -replace $pattern,('const string ModHash="' + $hash + '";')
    [IO.File]::WriteAllText("$out\Package.cs",$src)
    Invoke-ShiftCompiler @('/target:winexe','/platform:x64','/optimize+','/out:out\ShiftFour-Local.exe','/resource:out\ShiftFour.dll,Payload','/resource:LoaderFiles.txt,LoaderFiles','/r:System.IO.Compression.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','out\Package.cs','Window.cs')
    Get-FileHash -LiteralPath "$out\ShiftFour-Local.exe"
} finally { Pop-Location }

