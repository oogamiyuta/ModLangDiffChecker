''' <summary>
''' 新旧の原文ファイルと既訳ファイルを比較し、追加・変更・削除・変更なしに分類して
''' 既訳を引き継ぐ。削除キーは結果に含めない。
''' </summary>
Public Module DiffEngine

    ''' <param name="oldSource">旧バージョンの原文(en_us等)。</param>
    ''' <param name="newSource">新バージョンの原文(en_us等)。</param>
    ''' <param name="oldTranslation">旧バージョンの訳文(ja_jp等)。無い場合はNothing可。</param>
    ''' <param name="fillMode">既訳が無いキーの結果訳の埋め方。</param>
    Public Function Compare(oldSource As IDictionary(Of String, String),
                            newSource As IDictionary(Of String, String),
                            oldTranslation As IDictionary(Of String, String),
                            fillMode As AddedFillMode) As DiffResult
        Dim result As New DiffResult()
        Dim trans As IDictionary(Of String, String) =
            If(oldTranslation, New Dictionary(Of String, String)())

        For Each key In newSource.Keys
            Dim item As New DiffItem With {.Key = key, .NewSource = newSource(key)}
            Dim oldTrans As String = Nothing
            item.HasOldTranslation = trans.TryGetValue(key, oldTrans)
            item.OldTranslation = If(oldTrans, "")

            Dim oldSrc As String = Nothing
            If Not oldSource.TryGetValue(key, oldSrc) Then
                item.Kind = DiffKind.Added
                item.ResultTranslation = If(item.HasOldTranslation,
                                            item.OldTranslation,
                                            FillValue(item.NewSource, fillMode))
                item.Note = If(item.HasOldTranslation, "新規キー(既訳あり)", "新規キー(要翻訳)")
            Else
                item.OldSource = oldSrc
                If String.Equals(oldSrc, item.NewSource, StringComparison.Ordinal) Then
                    item.Kind = DiffKind.Unchanged
                    item.ResultTranslation = If(item.HasOldTranslation,
                                                item.OldTranslation,
                                                FillValue(item.NewSource, fillMode))
                    item.Note = If(item.HasOldTranslation, "", "既訳なし(要確認)")
                Else
                    item.Kind = DiffKind.Changed
                    item.ResultTranslation = If(item.HasOldTranslation,
                                                item.OldTranslation,
                                                FillValue(item.NewSource, fillMode))
                    item.Note = If(item.HasOldTranslation,
                                   "原文が変更されました(要確認)",
                                   "原文が変更されました・既訳なし(要確認)")
                End If
            End If
            result.Items.Add(item)
        Next

        For Each key In oldSource.Keys
            If newSource.ContainsKey(key) Then Continue For
            Dim oldTrans As String = Nothing
            Dim hasTrans = trans.TryGetValue(key, oldTrans)
            result.Items.Add(New DiffItem With {
                .Kind = DiffKind.Removed,
                .Key = key,
                .OldSource = oldSource(key),
                .OldTranslation = If(oldTrans, ""),
                .HasOldTranslation = hasTrans,
                .ResultTranslation = "",
                .Note = "削除キー(出力に含めません)"})
        Next

        result.Items = result.Items.
            OrderBy(Function(i) KindOrder(i.Kind)).
            ThenBy(Function(i) i.Key, StringComparer.Ordinal).
            ToList()
        Return result
    End Function

    Private Function KindOrder(kind As DiffKind) As Integer
        Select Case kind
            Case DiffKind.Added : Return 0
            Case DiffKind.Changed : Return 1
            Case DiffKind.Removed : Return 2
            Case Else : Return 3
        End Select
    End Function

    Private Function FillValue(newSource As String, fillMode As AddedFillMode) As String
        Return If(fillMode = AddedFillMode.English, newSource, "")
    End Function

    ''' <summary>結果訳をキー→訳文の辞書にする(削除キーは除く)。</summary>
    Public Function BuildMerged(result As DiffResult) As Dictionary(Of String, String)
        Dim merged As New Dictionary(Of String, String)(StringComparer.Ordinal)
        For Each item In result.Items
            If item.Kind = DiffKind.Removed Then Continue For
            merged(item.Key) = If(item.ResultTranslation, "")
        Next
        Return merged
    End Function
End Module
