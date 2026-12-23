param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference = 'Stop'
# Check the installed game's private bindings without loading Unity, starting
# a run or invoking any method that spends gems or changes the player's save.
Add-Type -Path "$GameDir\BepInEx\core\Mono.Cecil.dll"
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$GameDir\krumit_Data\Managed\Assembly-CSharp.dll")
try {
    $bindings = @{
        'StringResource/Keywords' = 'Mark MarkDescription STUNNED_DESCRIPTION'
        'StringResource/Buffs' = 'Marked FRENZIED_DESCRIPTION'
        'Code.dungeon.effects.Marked' = 'ModifyDirectDamage AfterDirectDamage'
        'Code.dungeon.iap.SteamDlcManager' = 'IsVarfaOwned'
        TileFactory = 'AllTiles TileById HuntersRifle Frenzy Tier1CompanionAbility Tier2CompanionAbility Tier3CompanionAbility PetFood'
        'Code.dungeon.effects.RequireConfirmationWithGoldCost' = '_goldCost OnActivate'
        DailyChallengeDialog = '_currentDate _bottomBar Scores Message SyncForDate IncrementDate OnScoreSuccess OnScoreFailure Begin'
        DailyScoreRow = 'Rank Name Score Duration'
        DailyChallengeUtil = 'DateToSeed GetChallengeForSeed BeginTodaysChallenge'
        'Code.dungeon.ui.Encyclopedia' = '_page RenderGrid tileGrid okCancelBottomBar'
        'Code.dungeon.ui.HelpDialog' = '_bottomBar gettingStartedLink wikiLink'
        'Code.dungeon.ui.EnterNameDialog' = '_okCancelBar nameInput'
        'Code.dungeon.ChoosePortraitDialog' = '_okCancelBottomBar codeInput'
        'Code.dungeon.ui.ImportDataDialog' = '_okCancelBottomBar codeInput'
        'Code.dungeon.ui.ExportDataDialog' = '_okCancelBottomBar code'
        'Code.dungeon.ui.ChooseModeDialog' = '_okCancelBottomBar GoExplorer'
        PerkDetailScreen = '_okCancelBottomBar'
        RunHistoryScreen = 'Content CancelBar CreateRows'
        RunDetailRow = 'Data Score Duration OnPointerClick'
        SettingsDialog = 'ResolutionDropdown LanguageDropdown OkCancelBottomBar'
        'Code.dungeon.ui.MutationDialog' = '_selectedMod _heroClass _okCancelBottomBar ClickRow Continue modListRoot heroIcons isBossMode'
        'Code.dungeon.ui.MutationRow' = '_challenge OnPointerClick Deselect'
        'Code.dungeon.ui.HeroIcon' = '_hero OnPointerClick'
        'Code.dungeon.ui.ExplorerDialog' = '_okCancelBottomBar labels toggles BuildCustomChallenge'
        ConfirmHeroScreen = '_currentHero WithCard Update BottomBar CustomMods RewardWidget'
        SelectHeroBehavior = 'CustomMods StartHandleTap'
        DailyChallenge = 'Name Description AvailableClasses SupportsBossMode UseBossMode'
        HeroFactory = 'Warrior Mage Rogue Priest Necromancer Hunter Electromancer'
        'Code.dungeon.effects.Companion' = 'Belt LevelUp CurrentXp XpToLevelUp'
        DraftScreen = '_selectedSlotIndex _selectedTile Update SelectTileInSlot TakeSelectedTile'
        TreasureScene = '_selectedTileIndex _isAnimationCompleted NumTileSelections SelectTileInSlot Ok StartDismiss Show'
        TraitSelectionScreen = '_selectedItemIndex Finished SelectRow Continue'
        TileTargetBehavior = 'Targeted OnPointerUp'
        TargetedEffect = 'TileTargetBehavior_Targeted OnActivate AfterApply'
        ShopBox = '_bottomBar Attach HandleItemClicked ShowBottomBar StartReroll'
        BuyItemView = '_item _currentShopModelIndex Show BuyCurrentItem OnKeyPress'
        DeckBox = '_okCancelBottomBar'
        'Code.dungeon.ui.SelectRewardOverviewDialog' = '_okOrDeckBar'
        NavigableMap = 'Update Show Dismiss OnContinueAction'
        VisitMapNodeView = 'Sync LocationDescription'
        ShowNextMapDestinationTask = 'Play'
        MonsterView = 'DeathOverlay ShowDeathIndicator'
        HeroCardView = 'DeathOverlay ShowDeathIndicator'
        MinionView = 'MonsterView ShowDeathIndicator'
        Monster = 'CurrentAttack AttackIndex Attacks FancyBossName Quote'
        BossIntroScene = 'Boss Quote Create Show OnKeyPress'
        Sounds = 'ERROR'
        DeathPredictor = 'SyncBattle'
        AttackEnemyTask = 'Play _activeUnitAtTimeOfAttack _monster AfterMonsterAttack'
        BattleScene = 'ShowFightButton'
        EndMonsterBattleTask = 'Execute'
        DungeonCompletionView = 'Sync Show RewardAmount UnusedItemBonusAmount'
        PlayerDeathTask = 'StartExecute'
        DefeatScreen = 'Show Dismiss SetupAndShowBottomBar OkCancelBottomBar'
        SummaryScreen = 'OnDismiss OnDismissAction ScoreValue SCORE_LABEL _BottomBar'
        'Code.dungeon.ui.ScoreCalculationDialog' = 'contentRoot Show Create'
        'Code.dungeon.ui.ScoreCalculationRow' = 'label value'
        UiStackManager = 'Peek Pop'
        MainMenuButtons = 'StartButton StartText DoIntroAnimation DoOutroAnimation'
        Cleanup = 'Reset'
    }
    foreach ($name in $bindings.Keys) {
        $type = $assembly.MainModule.GetType($name)
        if (!$type) { throw "Missing game type $name" }
        foreach ($member in $bindings[$name].Split(' ')) {
            if ($type.Fields.Name -notcontains $member -and $type.Methods.Name -notcontains $member) {
                throw "Missing game member $name.$member"
            }
        }
    }
    function Assert-GameCalls([string]$class, [string]$method, [string[]]$calls) {
        $type = $assembly.MainModule.GetType($class)
        $definition = $type.Methods | Where-Object Name -eq $method
        $stateMachine = $type.NestedTypes | Where-Object { $_.Name.StartsWith("<$method>d__") }
        if ($stateMachine) { $definition = $stateMachine.Methods | Where-Object Name -eq 'MoveNext' }
        $targets = $definition.Body.Instructions.Operand | Where-Object { $_ -is [Mono.Cecil.MethodReference] }
        foreach ($call in $calls) {
            if ($targets.Name -notcontains $call) { throw "Recheck game action $class.$method for $call" }
        }
    }
    Assert-GameCalls DraftScreen StartTakeSelectedTile @('AcquireTile','Invoke','Pop','Dismiss')
    Assert-GameCalls 'Code.dungeon.ui.MutationDialog' ClickRow @('Deselect','set_text','SelectHero')
    Assert-GameCalls 'Code.dungeon.ui.MutationDialog' Continue @('get_isOn','Begin')
    Assert-GameCalls 'Code.dungeon.ui.MutationRow' OnPointerClick @('Sync','Invoke')
    Assert-GameCalls 'Code.dungeon.ui.ExplorerDialog' Continue @('BuildCustomChallenge','Begin')
    Assert-GameCalls SelectHeroScene SetMods @('ModifyHeroesOnSelectScreen','SetupHeroCards')
    Assert-GameCalls SelectHeroBehavior StartHandleTap @('IsUnlocked','WithCard')
    Assert-GameCalls HeroFactory get_OwnedHeroes @('IsVarfaOwned')
    Assert-GameCalls 'Code.dungeon.effects.Marked' AfterDirectDamage @('Remove')
    $keywordNames = $assembly.MainModule.GetType('StringResource/Keywords').Fields.Name -replace '_',''
    $keywordInfo = $assembly.MainModule.GetType('KeywordUtil').Methods | Where-Object Name -eq 'GetKeywordInfo'
    $links = ($keywordInfo.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' }).Operand | Where-Object { $_ -cmatch '^[a-z]+$' -and $_ -ne 'card' }
    foreach ($id in $links) {
        $description = if ($id -eq 'stun') { 'StunnedDescription' } else { $id + 'Description' }
        if ($keywordNames -notcontains $id -or $keywordNames -notcontains $description) { throw "Unknown game keyword $id" }
    }
    Write-Output "PASS. Verified $($links.Count) game keywords and the Steam ranger ownership check."
    Assert-GameCalls ConfirmHeroScreen WithCard @('Attach','SelectMode','Push')
    Assert-GameCalls TargetedEffect OnActivate @('GetValidTargets','add_Targeted')
    Assert-GameCalls TreasureScene StartDismiss @('AddCard','Copy')
    Assert-GameCalls TraitSelectionScreen Continue @('CanSelectRow','AcquirePerkForCurrentHero')
    Assert-GameCalls ShopBox StartReroll @('UpdateGems','Attach')
    Assert-GameCalls BuyItemView BuyCurrentItem @('AddCard','UpdateGems','NotifyTilePurchasedInShop')
    Assert-GameCalls PlayerDeathTask StartExecute @('PutAwayBoard','NotifyPlayerDeath')
    Assert-GameCalls DefeatScreen OnXpBarAnimationCompleted @('SetupAndShowBottomBar')
    Assert-GameCalls SummaryScreen OnDismiss @('Invoke','AddPopListener')
    Assert-GameCalls UiStackManager Pop @('OnDismiss','Invoke','OnGainFocus')
    Assert-GameCalls SceneNavigator StartGoToMainMenu @('DismissAll','Reset')
    Assert-GameCalls MainMenuScene Show @('Load','Create','Show')
    Assert-GameCalls MainMenuButtons Show @('DoIntroAnimation')
    Assert-GameCalls MainMenuButtons Dismiss @('DoOutroAnimation')
    Assert-GameCalls PostDungeon SetupBottomBar @('Push')
    Write-Output 'PASS. Main menu opening and closing, save loading and post-dungeon screen bindings.'
    Assert-GameCalls DeathPredictor SyncBattle @('ShowDeathIndicator')
    Assert-GameCalls BattleScene ShowFightButton @('SyncBattle')
    Assert-GameCalls SelectTileInBeltTask ExecuteLogic @('SyncBattle')
    Assert-GameCalls VisitMapNodeView Sync @('get_CurrentDungeon')
    Assert-GameCalls LocationUtil StartShowMap @('StartAnimateJourney','StartShow')
    Assert-GameCalls DungeonCompletionView Create @('Sync')
    Assert-GameCalls BossIntro StartExecute @('Create','Show')
    Assert-GameCalls BossIntroScene Create @('Sync')
    Assert-GameCalls BossIntroScene Show @('Push')
    Assert-GameCalls BossIntroScene OnKeyPress @('IsConfirmButtonTapped','Pop')
    Assert-GameCalls ErrorMessageView Show @('PlayOneShot')
    $colorizer = $assembly.MainModule.GetType('StringResource/Colorizer').Methods | Where-Object Name -eq 'ColorizeStrings'
    $tags = ($colorizer.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' }).Operand -join '|'
    foreach ($pair in @('#heart|<sprite=2>', '#coin|<sprite=8>', '#attack-icon|<sprite=0>', '#perk-icon|<sprite=19>')) {
        if (!$tags.Contains($pair)) { throw "Check game sprite mapping $pair" }
    }
    Write-Output "PASS. Installed game bindings, boss intro, error sound, icons, map, combat indicators, victory, rewards and shop."
}
finally { $assembly.Dispose() }
