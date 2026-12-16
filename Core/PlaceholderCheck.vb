Imports System.Text.RegularExpressions

''' <summary>
''' 原文と訳文のプレースホルダ(%s、%1$s、%.2f、{0}、{name}等)と
''' 装飾コード(§a等の色・書式コード)の不整合を警告する。
''' 個数・種類・順序(位置指定なしの場合)がずれるとゲーム内表示が壊れるため、
''' 書き出し前の確認に使う。%%はリテラルとして除く。
''' </summary>
Public Module PlaceholderCheck

    Private ReadOnly TokenPattern As New Regex(
        "%(\d+\$)?[-+ 0,(#]*\d*(\.\d+)?[sdifouxXeEgGc%]|\{(\d+|[A-Za-z_][A-Za-z0-9_]*)\}|§.",
        RegexOptions.Compiled)
    Private ReadOnly ValidDecoration As New HashSet(Of Char)(
        "0123456789abcdefklmnorABCDEFKLMNOR".ToCharArray())

    ''' <summary>プレースホルダ+装飾コードの一覧(%%はリテラルなので除く)。</summary>
    Public Function Extract(text As String) As List(Of String)
        Dim list As New List(Of String)
        If String.IsNullOrEmpty(text) Then Return list
        For Each m As Match In TokenPattern.Matches(text)
            If m.Value = "%%" Then Continue For
            list.Add(Normalize(m.Value))
        Next
        Return list
    End Function

    Private Function Normalize(token As String) As String
        If token.StartsWith("§") AndAlso token.Length = 2 Then
            Return "§" & Char.ToLowerInvariant(token(1))
        End If
        Return token
    End Function

    ''' <summary>不正な装飾コード・ぶら下がりの%や§を列挙する。</summary>
    Public Function InvalidTokens(text As String) As List(Of String)
        Dim list As New List(Of String)
        If String.IsNullOrEmpty(text) Then Return list
        Dim i = 0
        While i < text.Length
            Dim c = text(i)
            If c = "§"c Then
                If i + 1 >= text.Length Then
                    list.Add("末尾の§(装飾コードが不完全)")
                    i += 1
                ElseIf Not ValidDecoration.Contains(text(i + 1)) Then
                    list.Add($"不正な装飾コード §{text(i + 1)}")
                    i += 2
                Else
                    i += 2
                End If
            ElseIf c = "%"c Then
                Dim m = TokenPattern.Match(text, i)
                If m.Success AndAlso m.Index = i Then
                    i += m.Length
                Else
                    list.Add("プレースホルダとして解釈できない%")
                    i += 1
                End If
            Else
                i += 1
            End If
        End While
        Return list
    End Function

    ''' <summary>対応していれば空文字、ずれていれば説明文を返す。</summary>
    Public Function Compare(source As String, translation As String) As String
        Dim problems As New List(Of String)
        For Each invalid In InvalidTokens(translation)
            problems.Add("訳文に" & invalid)
        Next

        Dim srcTokens = Extract(source)
        Dim transTokens = Extract(translation)
        Dim srcPlaceholders = srcTokens.Where(Function(t) Not t.StartsWith("§")).ToList()
        Dim transPlaceholders = transTokens.Where(Function(t) Not t.StartsWith("§")).ToList()
        Dim srcDecoration = srcTokens.Where(Function(t) t.StartsWith("§")).ToList()
        Dim transDecoration = transTokens.Where(Function(t) t.StartsWith("§")).ToList()

        ' 位置指定(%1$s)や名前付き({name})は並び替え可なので集合比較、
        ' 位置指定なし(%s等)は表示順に効くので順序も比較する
        Dim reorderable = srcPlaceholders.Any(
            Function(t) t.Contains("$") OrElse t.StartsWith("{"))
        Dim placeholdersOk As Boolean
        If reorderable Then
            placeholdersOk = SameMultiset(srcPlaceholders, transPlaceholders)
        Else
            placeholdersOk = srcPlaceholders.SequenceEqual(transPlaceholders)
        End If
        If Not placeholdersOk Then
            problems.Add($"プレースホルダ不一致: 原文[{String.Join(", ", srcPlaceholders)}] / " &
                         $"訳文[{String.Join(", ", transPlaceholders)}]")
        End If
        If Not SameMultiset(srcDecoration, transDecoration) Then
            problems.Add($"装飾コード不一致: 原文[{String.Join(", ", srcDecoration)}] / " &
                         $"訳文[{String.Join(", ", transDecoration)}]")
        End If
        Return String.Join("; ", problems)
    End Function

    Private Function SameMultiset(a As List(Of String), b As List(Of String)) As Boolean
        Return a.OrderBy(Function(s) s, StringComparer.Ordinal).
                 SequenceEqual(b.OrderBy(Function(s) s, StringComparer.Ordinal))
    End Function

    ''' <summary>
    ''' 差分全体を点検し、各行のPlaceholderWarningと備考へ警告を付ける。
    ''' 警告件数を返す。再実行しても備考へ重複追加しない。
    ''' </summary>
    Public Function Annotate(result As DiffResult) As Integer
        Dim count = 0
        For Each item In result.Items
            item.PlaceholderWarning = ""
            If item.Kind = DiffKind.Removed Then Continue For
            If String.IsNullOrEmpty(item.ResultTranslation) Then Continue For
            Dim msg = Compare(item.NewSource, item.ResultTranslation)
            If msg = "" Then Continue For
            item.PlaceholderWarning = msg
            count += 1
            Dim note = "プレースホルダ警告: " & msg
            If Not item.Note.Contains(note) Then
                item.Note = If(item.Note = "", note, item.Note & " / " & note)
            End If
        Next
        Return count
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
