#requires -Version 7
# 只读取编译后的元数据，避免依赖构建参数或单一配置声明。
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Dll,[string]$CecilPath="$PSScriptRoot/../vendor/bepinex5/BepInEx/core/Mono.Cecil.dll",[switch]$RequireDefaultEnabled)
$ErrorActionPreference='Stop'
Add-Type -LiteralPath $CecilPath
$module=[Mono.Cecil.ModuleDefinition]::ReadModule((Resolve-Path -LiteralPath $Dll).Path)
try {
    $types=@($module.GetTypes())
    $forbidden=$types.Name -cmatch '^(AutoPilot|TestRunIsolation|TestCursorIsolation|NativeStateWitness|PortraitTrial|BookOpening|CouncilPlan|HeroTalkPlan|LodgingTrial|MeiReturnMenu|SnowTransferProbe|ZhuReunionMenu|PracticePlan|LinanRun|StudyDrawRun|QingchengRest|PracticeEnergy|AuditPacing)$'
    if($forbidden){throw "玩家构建含测试类型 $($forbidden -join ', ')"}
    $calls=@($module.GetMemberReferences()).FullName
    $unexpected=$calls -match 'System.Environment::GetEnvironmentVariable|::(QueueStateEvent|QueueDeltaStateEvent|QueueEvent|WarpCursorPosition|set_lockState|set_timeScale|CaptureScreenshot(?:AsTexture|IntoRenderTexture)?|Quit)\(|SteamAPI::|AkSoundEngine::Suspend'
    if($unexpected){throw "玩家构建含测试调用 $($unexpected -join ', ')"}
    $assist=$module.GetType('Xunji.StoryMap.BattleAssist')
    if(!$module.GetType('Xunji.StoryMap.StoryMapPlugin') -or !$module.GetType('Xunji.ExecutionNative.NativeExecutionPort') -or
       !$module.GetType('Xunji.Product.BeaconBrowserModel') -or !$assist -or $module.Resources.Count -ne 8 -or
       $assist.Methods.Name -cmatch '^(SelectInIsolatedTest|TrialChoice|TeamChoiceReadyInTest|TrialBindWake|TrialBindGuard|TrialRoadStatus|get_TrialRoads)$'){
        throw '缺少玩家入口、执行或资源，或仍可从测试驱动选择减伤'
    }
    if($RequireDefaultEnabled){
        $awake=$module.GetType('Xunji.StoryMap.StoryMapPlugin').Methods | Where-Object Name -eq 'Awake'
        $bind=@($awake.Body.Instructions | Where-Object {
            $_.Operand -is [string] -and $_.Operand -ceq 'Enabled' -and $_.Previous.Operand -ceq 'General' -and
            $_.Next.OpCode.Code -eq 'Ldc_I4_1' -and $_.Next.Next.Next.Operand.FullName -like '*ConfigFile::Bind<System.Boolean>(*'
        })
        if($bind.Count -ne 1){throw '管理器直装须在无配置时默认启用'}
    }
    foreach($required in 'Install','Arm','Clear','LateUpdate','ToggleChoice','AdjustDuelHit','AdjustDuelHits','AdjustBattleHealth'){
        if($required -cnotin $assist.Methods.Name){throw "玩家战斗相助缺少 $required"}
    }
    $input=($assist.Methods | Where-Object Name -CEQ LateUpdate).Body.Instructions.Operand
    foreach($name in 'get_isFocused','get_f8Key','get_leftStickButton','get_wasPressedThisFrame','PlayerChoiceReady','Reserved','ToggleChoice'){
        if($name -cnotin $input.Name){throw "战前输入缺少 $name"}
    }
    if('get_TrialBadge' -cin $assist.Methods.Name){throw '玩家版包含取景接口'}
    $badge=$module.GetType('Xunji.StoryMap.AssistBadge')
    if($badge -or ('RefreshBadge' -cin $assist.Methods.Name)){
        if(!$badge -or 'RefreshBadge' -cnotin $input.Name){throw '相助入口未接入战斗界面'}
        $click=($assist.Methods|Where-Object Name -ceq 'ClickBadge').Body.Instructions.Operand
        foreach($name in 'get_isFocused','PlayerChoiceReady','ToggleChoice'){
            if($name -cnotin $click.Name){throw "战斗按钮缺少检查 $name"}
        }
        if('UnityEngine.EventSystems.IPointerClickHandler' -cnotin $badge.Interfaces.InterfaceType.FullName -or
           'OnPointerClick' -cnotin $badge.Methods.Name){throw '战斗按钮不接收点选'}
        $clear=($assist.Methods|Where-Object Name -ceq 'Clear').Body.Instructions.Operand
        if('RemoveBadge' -cnotin $clear.Name){throw '战斗按钮未跟随本场清除'}
    }
    [pscustomobject]@{sha256=(Get-FileHash -LiteralPath $Dll).Hash;types=$types.Count;resources=$module.Resources.Count;gameLaunched=$false}
} finally {
    $module.Dispose()
}
