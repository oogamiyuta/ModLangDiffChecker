Imports System.Text.RegularExpressions

''' <summary>
''' 原文と訳文のプレースホルダ(%s、%1$s、{0}、§色コード等)の対応確認。
''' 個数や種類がずれるとゲーム内表示が壊れるため、書き出し前の確認に使う。
''' </summary>
Public Module PlaceholderCheck

    Private ReadOnly PlaceholderPattern As New Regex(
        "%(\d+\$)?[sdif%]|\{\d+\}|§.", RegexOptions.Compiled)

    ''' <summary>プレースホルダの一覧(%%はリテラルなので除く)。</summary>
    Public Function Extract(text As String) As List(Of String)
        Dim list As New List(Of String)
        If String.IsNullOrEmpty(text) Then Return list
        For Each m As Match In PlaceholderPattern.Matches(text)
            If m.Value = "%%" Then Continue For
            list.Add(m.Value)
        Next
        Return list
    End Function

    ''' <summary>対応していれば空文字、ずれていれば説明文を返す。</summary>
    Public Function Compare(source As String, translation As String) As String
        Dim srcList = Extract(source)
        Dim transList = Extract(translation)
        Dim srcSorted = srcList.OrderBy(Function(s) s, StringComparer.Ordinal).ToList()
        Dim transSorted = transList.OrderBy(Function(s) s, StringComparer.Ordinal).ToList()
        If srcSorted.SequenceEqual(transSorted) Then Return ""
        Return $"プレースホルダ不一致: 原文[{String.Join(", ", srcList)}] / 訳文[{String.Join(", ", transList)}]"
    End Function

    ''' <summary>差分全体を点検し、問題のある行の説明一覧を返す(削除キーは除く)。</summary>
    Public Function CheckResult(result As DiffResult) As List(Of String)
        Dim problems As New List(Of String)
        For Each item In result.Items
            If item.Kind = DiffKind.Removed Then Continue For
            If String.IsNullOrEmpty(item.ResultTranslation) Then Continue For
            Dim msg = Compare(item.NewSource, item.ResultTranslation)
            If msg <> "" Then problems.Add($"{item.Key}: {msg}")
        Next
        Return problems
    End Function
End Module
