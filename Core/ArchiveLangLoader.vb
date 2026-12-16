Imports System.IO
Imports System.IO.Compression
Imports System.Text

''' <summary>
''' MODのJAR/ZIPを展開せずに直接読み、内部のlangファイル
''' (assets/&lt;namespace&gt;/lang/*.json|.lang 等)を取り出す。
''' 対象は利用者自身のローカルファイルのみ。アーカイブ内の他ファイルは
''' 書き出さず、翻訳データの同梱・再配布はしない。
''' パス指定は「アーカイブパス|内部エントリ名」形式も受け付ける。
''' </summary>
Public Module ArchiveLangLoader

    Private Const MaxEntryBytes As Long = 64L * 1024L * 1024L
    Public Const SpecSeparator As Char = "|"c

    Public Function IsArchiveFile(path As String) As Boolean
        If String.IsNullOrEmpty(path) Then Return False
        Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
        Return ext = ".jar" OrElse ext = ".zip"
    End Function

    ''' <summary>「archive.jar|assets/x/lang/en_us.json」を分解する。</summary>
    Public Sub SplitSpec(spec As String, ByRef archivePath As String,
                         ByRef entryName As String)
        archivePath = If(spec, "").Trim()
        entryName = ""
        Dim idx = archivePath.LastIndexOf(SpecSeparator)
        If idx > 0 Then
            Dim candidate = archivePath.Substring(0, idx)
            If IsArchiveFile(candidate) Then
                entryName = archivePath.Substring(idx + 1).Trim()
                archivePath = candidate
            End If
        End If
    End Sub

    Public Function MakeSpec(archivePath As String, entryName As String) As String
        If String.IsNullOrEmpty(entryName) Then Return archivePath
        Return archivePath & SpecSeparator & entryName
    End Function

    ''' <summary>通常ファイル・アーカイブ指定のどちらでも存在確認できる。</summary>
    Public Function ExistsSpec(spec As String) As Boolean
        Dim archivePath As String = Nothing, entryName As String = Nothing
        SplitSpec(spec, archivePath, entryName)
        Return File.Exists(archivePath)
    End Function

    ''' <summary>langファイルらしいエントリ名か(assets/*/lang/ または lang/ 配下)。</summary>
    Public Function IsLangEntry(entryName As String) As Boolean
        If String.IsNullOrEmpty(entryName) Then Return False
        Dim normalized = entryName.Replace("\"c, "/"c)
        If normalized.EndsWith("/") Then Return False
        Dim ext = System.IO.Path.GetExtension(normalized).ToLowerInvariant()
        If ext <> ".json" AndAlso ext <> ".lang" Then Return False
        Dim parts = normalized.Split("/"c)
        ' .../lang/<file> の形だけを対象にする(直下のlangフォルダも可)
        Return parts.Length >= 2 AndAlso
               String.Equals(parts(parts.Length - 2), "lang",
                             StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>アーカイブ内のlangエントリ一覧(名前順)。展開はしない。</summary>
    Public Function ListLangEntries(archivePath As String) As List(Of String)
        Dim names As New List(Of String)
        Using archive = ZipFile.OpenRead(archivePath)
            For Each entry In archive.Entries
                If IsLangEntry(entry.FullName) Then
                    names.Add(entry.FullName.Replace("\"c, "/"c))
                End If
            Next
        End Using
        names.Sort(StringComparer.OrdinalIgnoreCase)
        Return names
    End Function

    ''' <summary>
    ''' アーカイブ指定を読み込む。エントリ未指定で候補が1件ならそれを、
    ''' 複数なら推測せず候補一覧付きの例外にする(UI側で選ばせる)。
    ''' </summary>
    Public Function Load(spec As String) As LangFileData
        Dim archivePath As String = Nothing, entryName As String = Nothing
        SplitSpec(spec, archivePath, entryName)
        If entryName = "" Then
            Dim candidates = ListLangEntries(archivePath)
            If candidates.Count = 0 Then
                Throw New InvalidOperationException(
                    "アーカイブ内にlangファイル(assets/*/lang/*.json等)が見つかりませんでした。")
            End If
            If candidates.Count > 1 Then
                Throw New InvalidOperationException(
                    "アーカイブ内にlangファイルが複数あります。使うものを選んでください: " &
                    String.Join(", ", candidates))
            End If
            entryName = candidates(0)
        End If
        Return LoadEntry(archivePath, entryName)
    End Function

    ''' <summary>指定エントリだけをメモリ上で読み込む(ディスクへ展開しない)。</summary>
    Public Function LoadEntry(archivePath As String, entryName As String) As LangFileData
        If Not IsLangEntry(entryName) Then
            Throw New InvalidOperationException(
                $"langファイルではないエントリは読み込めません: {entryName}")
        End If
        Using archive = ZipFile.OpenRead(archivePath)
            Dim entry = archive.Entries.FirstOrDefault(
                Function(e) String.Equals(e.FullName.Replace("\"c, "/"c),
                                          entryName.Replace("\"c, "/"c),
                                          StringComparison.OrdinalIgnoreCase))
            If entry Is Nothing Then
                Throw New FileNotFoundException(
                    $"アーカイブ内にエントリがありません: {entryName}")
            End If
            If entry.Length > MaxEntryBytes Then
                Throw New InvalidOperationException(
                    $"langファイルが大きすぎます({entry.Length}バイト)。")
            End If
            Dim text As String
            Using stream = entry.Open()
                Using reader As New StreamReader(stream, Encoding.UTF8, True)
                    text = reader.ReadToEnd()
                End Using
            End Using
            Dim ext = System.IO.Path.GetExtension(entryName).ToLowerInvariant()
            Dim data = If(ext = ".lang",
                          LangFileIO.ParseLangText(text),
                          LangFileIO.ParseJsonText(text))
            data.SourcePath = MakeSpec(archivePath, entryName)
            data.Warnings.Insert(0, $"アーカイブ内ファイル: {entryName}")
            Return data
        End Using
    End Function
End Module
