# 用完整签名及指令目标比对方法体，避开重编译造成的令牌重排。调用方只读 Cecil 元数据。
function Get-MethodStamp($method) {
    $body=$method.Body
    if(!$body){throw "缺方法体 $method"}
    $regions=foreach($h in $body.ExceptionHandlers){
        ,@($h.HandlerType.ToString(),$h.TryStart.Offset,$h.TryEnd.Offset,$h.HandlerStart.Offset,
           $h.HandlerEnd.Offset,$h.FilterStart.Offset,$h.CatchType.FullName)
    }
    $ops=foreach($op in $body.Instructions){
        $v=$op.Operand
        if($v -is [Mono.Cecil.MemberReference]){$v=$v.FullName}
        elseif($v -is [Mono.Cecil.Cil.Instruction]){$v=$v.Offset}
        elseif($v -is [Mono.Cecil.Cil.Instruction[]]){$v=@($v | ForEach-Object Offset)}
        elseif($v -is [Mono.Cecil.Cil.VariableDefinition]){$v=$v.Index}
        elseif($v -is [Mono.Cecil.ParameterDefinition]){$v=$v.Index}
        elseif($null -ne $v -and $v -isnot [ValueType] -and $v -isnot [string]){throw "未识别指令 $op"}
        ,@($op.Offset,$op.OpCode.Name,$v)
    }
    $fields=[ordered]@{method=$method.FullName;init=$body.InitLocals;locals=@($body.Variables|ForEach-Object {$_.VariableType.FullName});ops=$ops;handlers=$regions}
    $text=ConvertTo-Json -InputObject $fields -Depth 7 -Compress
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($text)))
}
