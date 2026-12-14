# Read-only guard before local builds, benchmarks or diagnostic windows. A missing
# match is not proof that no game exists: inspect unfamiliar games before launch.
$gameNames = @('League of Legends','VALORANT-Win64-Shipping','cs2','dota2','Overwatch',
    'FortniteClient-Win64-Shipping','RocketLeague','HaloInfinite','eldenring',
    'Cyberpunk2077','bg3','bg3_dx11','helldivers2','Diablo IV','Wow','WowClassic',
    'Starfield','r5apex','RainbowSix','RainbowSix_Vulkan','Minecraft.Windows','GTA5')
$runningGames = @(Get-Process | Where-Object {
    $_.ProcessName -in $gameNames -or $_.ProcessName -like '*-Win64-Shipping'
} | Select-Object -ExpandProperty ProcessName -Unique)
if ($runningGames.Count -gt 0) {
    throw "Deferred while a game is running: $($runningGames -join ', '). Do not launch windows, build, or run GPU tests."
}
