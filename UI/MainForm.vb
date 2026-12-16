Imports System.IO
Imports System.Windows.Forms

''' <summary>
''' メイン画面。旧原文・新原文・既訳を選び、差分一覧と既訳引き継ぎ結果を表示する。
''' 結果訳は一覧上で直接編集できる。
''' </summary>
Public Class MainForm
    Inherits Form

    Private ReadOnly _txtOldSource As New TextBox()
    Private ReadOnly _txtNewSource As New TextBox()
    Private ReadOnly _txtOldTranslation As New TextBox()
    Private ReadOnly _chkFillEnglish As New CheckBox()
    Private ReadOnly _cmbFilter As New ComboBox()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _txtLog As New TextBox()
    Private ReadOnly _lblSummary As New Label()
    Private _result As DiffResult

    Public Sub New()
        Text = Edition.Title
        Width = 1100
        Height = 760
        StartPosition = FormStartPosition.CenterScreen
        AllowDrop = True
        BuildLayout()
        LoadSettings()
        AddHandler FormClosing, Sub() SaveSettings()
    End Sub

    Private Sub BuildLayout()
        Dim top As New TableLayoutPanel With {
            .Dock = DockStyle.Top, .Height = 150, .ColumnCount = 3, .RowCount = 4,
            .Padding = New Padding(8)}
        top.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 190))
        top.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        top.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 110))

        AddFileRow(top, 0, "旧バージョン原文(en_us等):", _txtOldSource)
        AddFileRow(top, 1, "新バージョン原文(en_us等):", _txtNewSource)
        AddFileRow(top, 2, "既訳(ja_jp等・任意):", _txtOldTranslation)

        _chkFillEnglish.Text = "既訳が無いキーは新しい原文で埋める(未チェックは空文字)"
        _chkFillEnglish.AutoSize = True
        _chkFillEnglish.Checked = True
        top.Controls.Add(_chkFillEnglish, 1, 3)

        Dim bar As New FlowLayoutPanel With {
            .Dock = DockStyle.Top, .Height = 40, .Padding = New Padding(8, 4, 8, 4)}
        Dim btnCompare As New Button With {.Text = "差分を比較する", .AutoSize = True}
        AddHandler btnCompare.Click, Sub() RunCompare()
        bar.Controls.Add(btnCompare)

        _cmbFilter.DropDownStyle = ComboBoxStyle.DropDownList
        _cmbFilter.Items.AddRange(New Object() {
            "すべて", "追加", "変更", "削除", "変更なし", "要確認のみ", "プレースホルダ警告のみ"})
        _cmbFilter.SelectedIndex = 0
        AddHandler _cmbFilter.SelectedIndexChanged, Sub() RefreshGrid()
        bar.Controls.Add(New Label With {.Text = "表示:", .AutoSize = True,
                                          .Margin = New Padding(12, 6, 2, 0)})
        bar.Controls.Add(_cmbFilter)

        Dim btnExportJson As New Button With {.Text = "結果訳を書き出す", .AutoSize = True}
        AddHandler btnExportJson.Click, Sub() ExportMerged()
        bar.Controls.Add(btnExportJson)

        Dim btnExportTsv As New Button With {.Text = "差分TSVを書き出す", .AutoSize = True}
        AddHandler btnExportTsv.Click, Sub() ExportTsv()
        bar.Controls.Add(btnExportTsv)

        Dim btnCheck As New Button With {.Text = "プレースホルダ確認", .AutoSize = True}
        AddHandler btnCheck.Click, Sub() CheckPlaceholders()
        bar.Controls.Add(btnCheck)

        _lblSummary.Dock = DockStyle.Top
        _lblSummary.Height = 24
        _lblSummary.Padding = New Padding(10, 4, 0, 0)
        _lblSummary.Text = "ファイルを選んで「差分を比較する」を押してください。"

        _grid.Dock = DockStyle.Fill
        _grid.AllowUserToAddRows = False
        _grid.AllowUserToDeleteRows = False
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "状態", .ReadOnly = True, .FillWeight = 8})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "キー", .ReadOnly = True, .FillWeight = 24})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "旧原文", .ReadOnly = True, .FillWeight = 20})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "新原文", .ReadOnly = True, .FillWeight = 20})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "既訳", .ReadOnly = True, .FillWeight = 18})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "結果訳(編集可)", .ReadOnly = False, .FillWeight = 22})
        _grid.Columns.Add(New DataGridViewTextBoxColumn With {
            .HeaderText = "備考", .ReadOnly = True, .FillWeight = 16})
        AddHandler _grid.CellValueChanged, AddressOf OnGridCellChanged

        _txtLog.Dock = DockStyle.Bottom
        _txtLog.Height = 90
        _txtLog.Multiline = True
        _txtLog.ReadOnly = True
        _txtLog.ScrollBars = ScrollBars.Vertical

        Dim proNote As New Label With {
            .Dock = DockStyle.Bottom, .Height = 22,
            .Padding = New Padding(10, 3, 0, 0),
            .Text = If(Edition.IsPro, "",
                       "有料版では自動翻訳連携・翻訳キャッシュ・リソースパック生成・フォルダ一括比較・雛形生成・Excel向けCSV・要再翻訳抽出が使えます。")}

        Controls.Add(_grid)
        Controls.Add(_txtLog)
        Controls.Add(proNote)
        Controls.Add(_lblSummary)
        Controls.Add(bar)
        Controls.Add(top)
    End Sub

    Private Sub AddFileRow(top As TableLayoutPanel, row As Integer,
                           labelText As String, box As TextBox)
        top.Controls.Add(New Label With {.Text = labelText, .AutoSize = True,
                                         .Margin = New Padding(0, 6, 0, 0)}, 0, row)
        box.Dock = DockStyle.Fill
        top.Controls.Add(box, 1, row)
        Dim btn As New Button With {.Text = "参照...", .AutoSize = True}
        AddHandler btn.Click, Sub() BrowseFile(box)
        top.Controls.Add(btn, 2, row)
    End Sub

    Private Sub BrowseFile(box As TextBox)
        Using dlg As New OpenFileDialog With {
            .Filter = "言語ファイル/MODアーカイブ(*.json;*.lang;*.jar;*.zip)|*.json;*.lang;*.jar;*.zip|" &
                      "言語ファイル(*.json;*.lang)|*.json;*.lang|すべてのファイル(*.*)|*.*"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            box.Text = ResolveArchiveSelection(dlg.FileName)
        End Using
    End Sub

    ''' <summary>JAR/ZIPなら内部langを選ばせ、「アーカイブ|エントリ」指定にする。</summary>
    Private Function ResolveArchiveSelection(path As String) As String
        If Not ArchiveLangLoader.IsArchiveFile(path) Then Return path
        Try
            Dim entries = ArchiveLangLoader.ListLangEntries(path)
            If entries.Count = 0 Then
                MessageBox.Show("アーカイブ内にlangファイル(assets/*/lang/*.json等)が見つかりませんでした。",
                                "確認", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return path
            End If
            If entries.Count = 1 Then
                Return ArchiveLangLoader.MakeSpec(path, entries(0))
            End If
            Dim chosen = ChooseArchiveEntry(entries)
            If chosen = "" Then Return path
            Return ArchiveLangLoader.MakeSpec(path, chosen)
        Catch ex As Exception
            MessageBox.Show($"アーカイブを読み込めませんでした。{vbLf}{ex.Message}",
                            "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return path
        End Try
    End Function

    Private Function ChooseArchiveEntry(entries As List(Of String)) As String
        Using dlg As New Form With {
            .Text = "アーカイブ内のlangファイルを選択", .Width = 560, .Height = 360,
            .StartPosition = FormStartPosition.CenterParent}
            Dim list As New ListBox With {.Dock = DockStyle.Fill}
            For Each entry In entries
                list.Items.Add(entry)
            Next
            list.SelectedIndex = 0
            Dim bar As New FlowLayoutPanel With {
                .Dock = DockStyle.Bottom, .Height = 44, .Padding = New Padding(8)}
            Dim btnOk As New Button With {.Text = "選択", .AutoSize = True,
                                          .DialogResult = DialogResult.OK}
            Dim btnCancel As New Button With {.Text = "キャンセル", .AutoSize = True,
                                              .DialogResult = DialogResult.Cancel}
            bar.Controls.Add(btnOk)
            bar.Controls.Add(btnCancel)
            dlg.Controls.Add(list)
            dlg.Controls.Add(bar)
            dlg.AcceptButton = btnOk
            dlg.CancelButton = btnCancel
            AddHandler list.DoubleClick, Sub() dlg.DialogResult = DialogResult.OK
            If dlg.ShowDialog(Me) = DialogResult.OK AndAlso list.SelectedItem IsNot Nothing Then
                Return CStr(list.SelectedItem)
            End If
            Return ""
        End Using
    End Function

    Private Sub RunCompare()
        Try
            If Not ArchiveLangLoader.ExistsSpec(_txtOldSource.Text.Trim()) OrElse
               Not ArchiveLangLoader.ExistsSpec(_txtNewSource.Text.Trim()) Then
                MessageBox.Show("旧原文と新原文のファイルを選んでください。",
                                "確認", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            Dim oldSrc = LangFileIO.Load(_txtOldSource.Text.Trim())
            Dim newSrc = LangFileIO.Load(_txtNewSource.Text.Trim())
            Dim oldTrans As LangFileData = Nothing
            If _txtOldTranslation.Text.Trim() <> "" Then
                oldTrans = LangFileIO.Load(_txtOldTranslation.Text.Trim())
            End If

            _result = DiffEngine.Compare(
                oldSrc.Entries, newSrc.Entries,
                If(oldTrans?.Entries, Nothing),
                If(_chkFillEnglish.Checked, AddedFillMode.English, AddedFillMode.Empty))

            Dim placeholderWarnings = PlaceholderCheck.Annotate(_result)
            _lblSummary.Text =
                $"追加 {_result.AddedCount}件 / 変更 {_result.ChangedCount}件 / " &
                $"削除 {_result.RemovedCount}件 / 変更なし {_result.UnchangedCount}件 / " &
                $"要確認 {_result.NeedsReviewCount}件 / " &
                $"プレースホルダ警告 {placeholderWarnings}件"
            Log($"比較完了: 旧原文{oldSrc.Entries.Count}キー、新原文{newSrc.Entries.Count}キー" &
                If(oldTrans Is Nothing, "、既訳なし", $"、既訳{oldTrans.Entries.Count}キー"))
            For Each w In oldSrc.Warnings.Concat(newSrc.Warnings).
                    Concat(If(oldTrans?.Warnings, New List(Of String)()))
                Log("警告: " & w)
            Next
            RefreshGrid()
            SaveSettings()
        Catch ex As Exception
            MessageBox.Show($"読み込みに失敗しました。{vbLf}{ex.Message}",
                            "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub RefreshGrid()
        _grid.Rows.Clear()
        If _result Is Nothing Then Return
        Dim filter = CStr(_cmbFilter.SelectedItem)
        For Each item In _result.Items
            If filter = "要確認のみ" AndAlso Not item.Note.Contains("要確認") Then Continue For
            If filter = "プレースホルダ警告のみ" AndAlso
               item.PlaceholderWarning = "" Then Continue For
            If filter <> "すべて" AndAlso filter <> "要確認のみ" AndAlso
               filter <> "プレースホルダ警告のみ" AndAlso
               item.KindLabel <> filter Then Continue For
            Dim rowIndex = _grid.Rows.Add(item.KindLabel, item.Key, item.OldSource,
                                          item.NewSource, item.OldTranslation,
                                          item.ResultTranslation, item.Note)
            _grid.Rows(rowIndex).Tag = item
        Next
    End Sub

    Private Sub OnGridCellChanged(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse e.ColumnIndex <> 5 Then Return
        Dim item = TryCast(_grid.Rows(e.RowIndex).Tag, DiffItem)
        If item Is Nothing Then Return
        item.ResultTranslation = CStr(If(_grid.Rows(e.RowIndex).Cells(5).Value, ""))
    End Sub

    ''' <summary>現在の差分結果(有料版画面からも使う)。</summary>
    Public ReadOnly Property CurrentResult As DiffResult
        Get
            Return _result
        End Get
    End Property

    Private Function RequireResult() As Boolean
        If _result IsNot Nothing Then Return True
        MessageBox.Show("先に「差分を比較する」を実行してください。",
                        "確認", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return False
    End Function

    Private Sub ExportMerged()
        If Not RequireResult() Then Return
        Using dlg As New SaveFileDialog With {
            .Filter = "lang JSON(*.json)|*.json|旧形式lang(*.lang)|*.lang",
            .FileName = "ja_jp.json"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            LangFileIO.Save(DiffEngine.BuildMerged(_result), dlg.FileName)
            Log($"結果訳を書き出しました: {dlg.FileName}")
        End Using
    End Sub

    Private Sub ExportTsv()
        If Not RequireResult() Then Return
        Using dlg As New SaveFileDialog With {
            .Filter = "TSV(*.tsv)|*.tsv", .FileName = "diff-report.tsv"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            LangFileIO.ExportTsv(_result, dlg.FileName)
            Log($"差分TSVを書き出しました: {dlg.FileName}")
        End Using
    End Sub

    Private Sub CheckPlaceholders()
        If Not RequireResult() Then Return
        Dim problems = PlaceholderCheck.CheckResult(_result)
        If problems.Count = 0 Then
            Log("プレースホルダ確認: 問題なし")
            MessageBox.Show("プレースホルダの不一致はありませんでした。",
                            "確認結果", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Else
            Log($"プレースホルダ確認: {problems.Count}件の不一致")
            For Each p In problems
                Log("  " & p)
            Next
            MessageBox.Show($"{problems.Count}件の不一致があります。詳細は下部のログを見てください。",
                            "確認結果", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End If
    End Sub

    Private Sub Log(message As String)
        _txtLog.AppendText(message & vbCrLf)
    End Sub

    Private Sub LoadSettings()
        Dim s = SettingsStore.Load()
        _txtOldSource.Text = s.OldSourcePath
        _txtNewSource.Text = s.NewSourcePath
        _txtOldTranslation.Text = s.OldTranslationPath
        _chkFillEnglish.Checked = s.FillWithEnglish
    End Sub

    Private Sub SaveSettings()
        Try
            SettingsStore.Save(New AppSettings With {
                .OldSourcePath = _txtOldSource.Text.Trim(),
                .NewSourcePath = _txtNewSource.Text.Trim(),
                .OldTranslationPath = _txtOldTranslation.Text.Trim(),
                .FillWithEnglish = _chkFillEnglish.Checked})
        Catch
            ' 設定保存の失敗で本体を止めない
        End Try
    End Sub
End Class
