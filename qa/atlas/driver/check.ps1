# Compile the live planner, ticket, route search and inventory binding without loading the game.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$files='Campaign','CampaignRules','MarketPlan','PilotWatch','RouteStudy','CueBindings'
Add-Type -Path (@($files|%{"$root\src\$_.cs"}) + "$root\Native20\Shared\CampaignNote.cs" + "$PSScriptRoot\Fakes.cs" + "$PSScriptRoot\Cases.cs")
"Campaign decision path: $([PrismHUD.CampaignProbe]::Run()) assertions"
