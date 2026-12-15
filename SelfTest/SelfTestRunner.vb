Imports System.IO
Imports System.Text

''' <summary>
''' --selftest 用の自動検証。架空のサンプルだけで、意図した出力を機械検証する。
''' 全合格で終了コード0、1件でも失敗で1。
''' </summary>
Public Module SelfTestRunner

    Private _passed As Integer
    Private _failed As Integer
    Private ReadOnly _lines As New List(Of String)

    Public Function Run(outputDir As String) As Integer
        _passed = 0
        _failed = 0
        _lines.Clear()
        Directory.CreateDirectory(outputDir)

        Try
            RunAll(outputDir)
        Catch ex As Exception
            Check("例外なく完了する", False, ex.ToString())
        End Try

        _lines.Add($"結果: {_passed}件合格 / {_failed}件失敗")
        Dim report = String.Join(vbLf, _lines) & vbLf
        File.WriteAllText(Path.Combine(outputDir, "selftest-report.txt"),
                          report, New UTF8Encoding(False))
        Console.WriteLine(report)
        Return If(_failed = 0, 0, 1)
    End Function

    Private Sub Check(name As String, condition As Boolean, Optional detail As String = "")
        If condition Then
            _passed += 1
            _lines.Add($"[合格] {name}")
        Else
            _failed += 1
            _lines.Add($"[失敗] {name} {detail}")
        End If
    End Sub

    Private Sub RunAll(outputDir As String)
        ' --- JSON読み込み ---
        Dim flat = LangFileIO.ParseJsonText(
            "{""item.fictional.star_wand"": ""Star Wand"", ""block.fictional.moon_stone"": ""Moon Stone""}")
        Check("JSONフラット読み込み", flat.Entries.Count = 2 AndAlso
              flat.Entries("item.fictional.star_wand") = "Star Wand")

        Dim nested = LangFileIO.ParseJsonText(
            "{""item"": {""fictional"": {""star_wand"": ""Star Wand""}}}")
        Check("JSON入れ子の平坦化",
              nested.Entries.TryGetValue("item.fictional.star_wand", Nothing) AndAlso
              nested.Entries("item.fictional.star_wand") = "Star Wand")

        Dim dup = LangFileIO.ParseJsonText("{""a"": ""1"", ""a"": ""2""}")
        Check("重複キーは後勝ち+警告",
              dup.Entries("a") = "2" AndAlso dup.Warnings.Count = 1)

        Dim nonString = LangFileIO.ParseJsonText("{""a"": 42, ""b"": null}")
        Check("文字列以外は生テキスト保持+警告",
              nonString.Entries("a") = "42" AndAlso nonString.Entries("b") = "" AndAlso
              nonString.Warnings.Count = 2)

        Dim invalidThrew = False
        Try
            LangFileIO.ParseJsonText("{not json")
        Catch
            invalidThrew = True
        End Try
        Check("壊れたJSONは例外になる", invalidThrew)

        Dim rootThrew = False
        Try
            LangFileIO.ParseJsonText("[1,2]")
        Catch ex As FormatException
            rootThrew = True
        End Try
        Check("ルートが配列のJSONはFormatException", rootThrew)

        ' --- .lang読み込み ---
        Dim lang = LangFileIO.ParseLangText(
            "# コメント" & vbLf & "item.fictional.star_wand=Star Wand" & vbLf &
            vbLf & "壊れた行" & vbLf & "key.with=equals=sign")
        Check(".lang読み込み(コメント・壊れた行・=含み)",
              lang.Entries.Count = 2 AndAlso
              lang.Entries("key.with") = "equals=sign" AndAlso
              lang.Warnings.Count = 1)

        ' --- 差分分類と既訳引き継ぎ ---
        Dim oldSrc As New Dictionary(Of String, String) From {
            {"item.fictional.star_wand", "Star Wand"},
            {"item.fictional.moon_bow", "Moon Bow"},
            {"item.fictional.old_charm", "Old Charm"},
            {"item.fictional.sun_shield", "Sun Shield"}}
        Dim newSrc As New Dictionary(Of String, String) From {
            {"item.fictional.star_wand", "Star Wand"},
            {"item.fictional.moon_bow", "Moon Bow Mk2"},
            {"item.fictional.sun_shield", "Sun Shield"},
            {"item.fictional.comet_boots", "Comet Boots"}}
        Dim oldJa As New Dictionary(Of String, String) From {
            {"item.fictional.star_wand", "星の杖"},
            {"item.fictional.moon_bow", "月の弓"},
            {"item.fictional.old_charm", "古いお守り"}}

        Dim result = DiffEngine.Compare(oldSrc, newSrc, oldJa, AddedFillMode.English)
        Check("差分件数(追加1/変更1/削除1/変更なし2)",
              result.AddedCount = 1 AndAlso result.ChangedCount = 1 AndAlso
              result.RemovedCount = 1 AndAlso result.UnchangedCount = 2,
              LangFileIO.ReportText(result))

        Dim byKey = result.Items.ToDictionary(Function(i) i.Key)
        Check("変更なしは既訳を引き継ぐ",
              byKey("item.fictional.star_wand").ResultTranslation = "星の杖")
        Check("原文変更は既訳を残して要確認",
              byKey("item.fictional.moon_bow").ResultTranslation = "月の弓" AndAlso
              byKey("item.fictional.moon_bow").Note.Contains("要確認"))
        Check("追加キーは原文で埋める(Englishモード)",
              byKey("item.fictional.comet_boots").ResultTranslation = "Comet Boots")
        Check("既訳なしの変更なしは要確認",
              byKey("item.fictional.sun_shield").Note.Contains("要確認"))

        Dim emptyMode = DiffEngine.Compare(oldSrc, newSrc, oldJa, AddedFillMode.Empty)
        Dim emptyByKey = emptyMode.Items.ToDictionary(Function(i) i.Key)
        Check("追加キーは空文字(Emptyモード)",
              emptyByKey("item.fictional.comet_boots").ResultTranslation = "")

        Dim noTrans = DiffEngine.Compare(oldSrc, newSrc, Nothing, AddedFillMode.English)
        Check("既訳なしでも比較できる",
              noTrans.Items.All(Function(i) i.Kind = DiffKind.Removed OrElse
                                             i.ResultTranslation <> ""))

        Dim merged = DiffEngine.BuildMerged(result)
        Check("結果訳は新原文のキー集合と一致し削除キーを含まない",
              merged.Count = newSrc.Count AndAlso
              Not merged.ContainsKey("item.fictional.old_charm") AndAlso
              merged("item.fictional.star_wand") = "星の杖")

        Dim emptyResult = DiffEngine.Compare(
            New Dictionary(Of String, String)(), New Dictionary(Of String, String)(),
            Nothing, AddedFillMode.Empty)
        Check("空同士の比較は0件", emptyResult.Items.Count = 0)

        Check("並び順は追加→変更→削除→変更なし",
              result.Items(0).Kind = DiffKind.Added AndAlso
              result.Items(1).Kind = DiffKind.Changed AndAlso
              result.Items(2).Kind = DiffKind.Removed)

        ' --- 書き出し ---
        Dim jsonText = LangFileIO.ToJsonText(merged)
        Check("JSON書き出しは日本語をエスケープしない",
              jsonText.Contains("星の杖") AndAlso Not jsonText.Contains("\u661f"))
        Dim roundTrip = LangFileIO.ParseJsonText(jsonText)
        Check("JSON書き出し→読み込みで一致",
              roundTrip.Entries.Count = merged.Count AndAlso
              roundTrip.Entries("item.fictional.moon_bow") = "月の弓")
        Check("JSONキーは整列している",
              jsonText.IndexOf("comet_boots", StringComparison.Ordinal) <
              jsonText.IndexOf("moon_bow", StringComparison.Ordinal))

        Dim langText = LangFileIO.ToLangText(merged)
        Dim langRoundTrip = LangFileIO.ParseLangText(langText)
        Check(".lang書き出し→読み込みで一致",
              langRoundTrip.Entries("item.fictional.star_wand") = "星の杖")

        Dim tsvPath = Path.Combine(outputDir, "sample-diff.tsv")
        LangFileIO.ExportTsv(result, tsvPath)
        Dim tsv = File.ReadAllText(tsvPath, Encoding.UTF8)
        Check("TSV書き出し(見出し+追加行)",
              tsv.Contains("状態") AndAlso tsv.Contains("comet_boots") AndAlso
              tsv.Contains("追加"))

        Dim reportText = LangFileIO.ReportText(result)
        Check("レポートに件数が入る",
              reportText.Contains("追加: 1件") AndAlso reportText.Contains("削除: 1件"))

        ' --- プレースホルダ確認 ---
        Check("プレースホルダ一致(%s)",
              PlaceholderCheck.Compare("Give %s to %s", "%sを%sに渡す") = "")
        Check("プレースホルダ不足を検出",
              PlaceholderCheck.Compare("Give %s", "渡す") <> "")
        Check("プレースホルダ位置指定と{0}と色コード",
              PlaceholderCheck.Compare("§a%1$s has {0}", "§a%1$sは{0}") = "" AndAlso
              PlaceholderCheck.Compare("§a%1$s", "%1$s") <> "")
        Check("%%はリテラルとして無視",
              PlaceholderCheck.Compare("100%%", "100パーセント") = "")

        Dim badResult = DiffEngine.Compare(
            New Dictionary(Of String, String) From {{"k", "Give %s"}},
            New Dictionary(Of String, String) From {{"k", "Give %s"}},
            New Dictionary(Of String, String) From {{"k", "渡す"}},
            AddedFillMode.Empty)
        Check("差分全体のプレースホルダ点検",
              PlaceholderCheck.CheckResult(badResult).Count = 1 AndAlso
              PlaceholderCheck.CheckResult(result).Count = 0)

        ' --- 設定 ---
        Dim settingsPath = Path.Combine(outputDir, "test-settings.json")
        SettingsStore.SaveTo(New AppSettings With {
            .OldSourcePath = "old.json", .FillWithEnglish = False}, settingsPath)
        Dim loaded = SettingsStore.LoadFrom(settingsPath)
        Check("設定の保存→読み込み",
              loaded.OldSourcePath = "old.json" AndAlso Not loaded.FillWithEnglish)
        Check("無い設定ファイルは既定値",
              SettingsStore.LoadFrom(Path.Combine(outputDir, "no-such.json")).FillWithEnglish)

        ' --- サンプル生成(架空文のみ) ---
        LangFileIO.Save(oldSrc, Path.Combine(outputDir, "sample_old_en_us.json"))
        LangFileIO.Save(newSrc, Path.Combine(outputDir, "sample_new_en_us.json"))
        LangFileIO.Save(oldJa, Path.Combine(outputDir, "sample_old_ja_jp.json"))
        LangFileIO.Save(merged, Path.Combine(outputDir, "sample_merged_ja_jp.json"))
        Check("サンプルファイル生成",
              File.Exists(Path.Combine(outputDir, "sample_merged_ja_jp.json")))

        Check("エディション表示", Edition.Title.Contains(Edition.EditionName))
    End Sub
End Module
