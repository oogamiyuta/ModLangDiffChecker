Imports System.IO
Imports System.Text
Imports System.Text.Encodings.Web
Imports System.Text.Json

''' <summary>
''' 言語ファイル(lang JSON / 旧形式 .lang)の読み書き。
''' 対象は利用者自身のローカルファイルのみで、翻訳データの同梱・再配布はしない。
''' </summary>
Public Module LangFileIO

    ''' <summary>
    ''' 拡張子で形式を判定して読み込む(.json / .lang)。
    ''' MODのJAR/ZIP(.jar / .zip、「アーカイブ|内部エントリ」指定含む)は
    ''' 展開せず内部のlangファイルを直接読み込む。
    ''' </summary>
    Public Function Load(path As String) As LangFileData
        Dim archivePath As String = Nothing, entryName As String = Nothing
        ArchiveLangLoader.SplitSpec(path, archivePath, entryName)
        If ArchiveLangLoader.IsArchiveFile(archivePath) Then
            Return ArchiveLangLoader.Load(path)
        End If
        Dim text = File.ReadAllText(path, Encoding.UTF8)
        Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
        Dim data As LangFileData
        If ext = ".lang" Then
            data = ParseLangText(text)
        Else
            data = ParseJsonText(text)
        End If
        data.SourcePath = path
        Return data
    End Function

    ''' <summary>
    ''' lang JSON(フラットなキー→文字列)を読み込む。
    ''' 入れ子オブジェクトは「親.子」キーへ平坦化し、文字列以外は生テキストを保持して警告する。
    ''' 重複キーは後勝ちで警告する。
    ''' </summary>
    Public Function ParseJsonText(text As String) As LangFileData
        Dim data As New LangFileData With {.Format = "json"}
        Using doc = JsonDocument.Parse(text)
            If doc.RootElement.ValueKind <> JsonValueKind.Object Then
                Throw New FormatException("lang JSONのルートはオブジェクトである必要があります。")
            End If
            FlattenObject(doc.RootElement, "", data)
        End Using
        Return data
    End Function

    Private Sub FlattenObject(element As JsonElement, prefix As String, data As LangFileData)
        For Each prop In element.EnumerateObject()
            Dim key = If(prefix = "", prop.Name, prefix & "." & prop.Name)
            Select Case prop.Value.ValueKind
                Case JsonValueKind.Object
                    FlattenObject(prop.Value, key, data)
                Case JsonValueKind.String
                    AddEntry(data, key, prop.Value.GetString())
                Case JsonValueKind.Null
                    AddEntry(data, key, "")
                    data.Warnings.Add($"キー「{key}」の値がnullのため空文字として扱いました。")
                Case Else
                    AddEntry(data, key, prop.Value.GetRawText())
                    data.Warnings.Add($"キー「{key}」の値が文字列ではないため生テキストを保持しました。")
            End Select
        Next
    End Sub

    Private Sub AddEntry(data As LangFileData, key As String, value As String)
        If data.Entries.ContainsKey(key) Then
            data.Warnings.Add($"キー「{key}」が重複しています。後の値を採用しました。")
        End If
        data.Entries(key) = If(value, "")
    End Sub

    ''' <summary>旧形式 .lang(key=value、#コメント)を読み込む。</summary>
    Public Function ParseLangText(text As String) As LangFileData
        Dim data As New LangFileData With {.Format = "lang"}
        Dim lines = text.Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split(vbLf)
        For Each rawLine In lines
            Dim line = rawLine.Trim()
            If line = "" OrElse line.StartsWith("#") Then Continue For
            Dim eq = line.IndexOf("="c)
            If eq <= 0 Then
                data.Warnings.Add($"解釈できない行を読み飛ばしました: {line}")
                Continue For
            End If
            Dim key = line.Substring(0, eq).Trim()
            Dim value = line.Substring(eq + 1).Trim()
            AddEntry(data, key, value)
        Next
        Return data
    End Function

    ''' <summary>キー順(序数比較)に整列したlang JSONテキストを作る。日本語はエスケープしない。</summary>
    Public Function ToJsonText(entries As IDictionary(Of String, String)) As String
        Using ms As New MemoryStream()
            Dim options As New JsonWriterOptions With {
                .Indented = True,
                .Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping}
            Using writer As New Utf8JsonWriter(ms, options)
                writer.WriteStartObject()
                For Each key In entries.Keys.OrderBy(Function(k) k, StringComparer.Ordinal)
                    writer.WriteString(key, If(entries(key), ""))
                Next
                writer.WriteEndObject()
            End Using
            Return Encoding.UTF8.GetString(ms.ToArray()) & vbLf
        End Using
    End Function

    ''' <summary>旧形式 .lang テキストを作る(改行は \n に変換)。</summary>
    Public Function ToLangText(entries As IDictionary(Of String, String)) As String
        Dim sb As New StringBuilder()
        For Each key In entries.Keys.OrderBy(Function(k) k, StringComparer.Ordinal)
            Dim value = If(entries(key), "").Replace(vbCrLf, "\n").Replace(vbLf, "\n")
            sb.Append(key).Append("=").Append(value).Append(vbLf)
        Next
        Return sb.ToString()
    End Function

    ''' <summary>拡張子(.json / .lang)に合わせて書き出す。UTF-8(BOMなし)。</summary>
    Public Sub Save(entries As IDictionary(Of String, String), path As String)
        Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
        Dim text = If(ext = ".lang", ToLangText(entries), ToJsonText(entries))
        File.WriteAllText(path, text, New UTF8Encoding(False))
    End Sub

    ''' <summary>差分一覧をTSVで書き出す(表計算ソフトで開ける形式)。</summary>
    Public Sub ExportTsv(result As DiffResult, path As String)
        Dim sb As New StringBuilder()
        sb.AppendLine(String.Join(vbTab, "状態", "キー", "旧原文", "新原文", "既訳", "結果訳", "備考"))
        For Each item In result.Items
            sb.AppendLine(String.Join(vbTab,
                EscapeTsv(item.KindLabel), EscapeTsv(item.Key),
                EscapeTsv(item.OldSource), EscapeTsv(item.NewSource),
                EscapeTsv(item.OldTranslation), EscapeTsv(item.ResultTranslation),
                EscapeTsv(item.Note)))
        Next
        File.WriteAllText(path, sb.ToString(), New UTF8Encoding(True))
    End Sub

    Private Function EscapeTsv(value As String) As String
        Return If(value, "").Replace(vbTab, " ").Replace(vbCrLf, "\n").Replace(vbLf, "\n")
    End Function

    ''' <summary>件数サマリーのテキスト。</summary>
    Public Function ReportText(result As DiffResult) As String
        Dim sb As New StringBuilder()
        sb.AppendLine($"追加: {result.AddedCount}件")
        sb.AppendLine($"変更: {result.ChangedCount}件")
        sb.AppendLine($"削除: {result.RemovedCount}件")
        sb.AppendLine($"変更なし: {result.UnchangedCount}件")
        sb.AppendLine($"要確認: {result.NeedsReviewCount}件")
        Return sb.ToString()
    End Function
End Module
