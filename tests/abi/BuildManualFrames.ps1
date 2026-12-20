param([Parameter(Mandatory)][string] $Source, [switch] $Automatic)
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path -LiteralPath $Source).Path
if ((Get-FileHash -LiteralPath (Join-Path $src 'raylib.h')).Hash -ne '047e7255f93f8c34039cab906ad76136706b5c7b4c5b5b065d84141963ee9b6b') {
    throw "Expected unmodified raylib 6.0 header."
}
$destination = Join-Path $PWD ('artifacts/probe-' + [guid]::NewGuid().ToString('N'))
New-Item -Type Directory -Path $destination | Out-Null
Copy-Item -LiteralPath $src -Destination (Join-Path $destination 'src') -Recurse
$backend = Join-Path $destination 'src/platforms/rcore_desktop_glfw.c'
$code = [IO.File]::ReadAllText($backend)
foreach ($operation in 'SwapScreenBuffer','PollInputEvents') {
    $name = if ($operation -eq 'SwapScreenBuffer') { 'Swaps' } else { 'Polls' }
    $pattern = "(?m)^void $operation\(void\)\s*\{"
    if ([regex]::Matches($code, $pattern).Count -ne 1) { throw "Unexpected source for $operation." }
    $instrumented = @"
static int Probe$name;
__declspec(dllexport) int RayNetTest$name(void) { return Probe$name; }
void $operation(void)
{
    Probe$name++;
"@
    $code = [regex]::Replace($code, $pattern, $instrumented)
}
$launch = 'int result = system(cmd);'
if (!$code.Contains($launch)) { throw 'OpenURL no longer uses the expected launcher.' }
$intercept = @"
static int CorrectLaunch;
__declspec(dllexport) int RayNetTestUrl(void) { return CorrectLaunch; }
void OpenURL(const char *url)
"@
$code = $code.Replace('void OpenURL(const char *url)', $intercept)
$code = $code.Replace($launch, 'CorrectLaunch = strcmp(cmd, "explorer \"https://example.invalid/fixture\"") == 0; int result = 0;')
[IO.File]::WriteAllText($backend, $code)
Push-Location (Join-Path $destination 'src')
try {
    $control = [int](!$Automatic)
    $compilerOptions = @(
        '/nologo', '/std:c11', '/MD', '/Od', '/LD', '/D_CRT_SECURE_NO_WARNINGS',
        '/DPLATFORM_DESKTOP', '/DGRAPHICS_API_OPENGL_33', '/DBUILD_LIBTYPE_SHARED',
        "/DSUPPORT_CUSTOM_FRAME_CONTROL=$control", '/Iexternal/glfw/include',
        'rcore.c', 'rglfw.c', 'rmodels.c', 'rshapes.c', 'rtext.c', 'rtextures.c', 'raudio.c',
        '/link', '/OUT:../raylib.dll', 'user32.lib', 'gdi32.lib', 'opengl32.lib', 'shell32.lib', 'winmm.lib'
    )
    cl.exe @compilerOptions | Out-Host
    if ($LASTEXITCODE) { throw 'Native compile failed.' }
}
finally { Pop-Location }
(Resolve-Path -LiteralPath (Join-Path $destination 'raylib.dll')).Path
