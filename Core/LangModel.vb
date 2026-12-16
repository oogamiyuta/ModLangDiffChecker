''' <summary>差分の種類。</summary>
Public Enum DiffKind
    Added
    Changed
    Removed
    Unchanged
End Enum

''' <summary>追加キー(既訳なし)の結果訳の埋め方。</summary>
Public Enum AddedFillMode
    ''' <summary>空文字にする(未訳として目立たせる)。</summary>
    Empty
    ''' <summary>新しい原文をそのまま入れる(ゲーム内で空白にならない)。</summary>
    English
End Enum

''' <summary>読み込んだ言語ファイル1件分。</summary>
Public Class LangFileData
    Public Property SourcePath As String = ""
    Public Property Format As String = ""
    Public Property Entries As New Dictionary(Of String, String)(StringComparer.Ordinal)
    Public Property Warnings As New List(Of String)
End Class

''' <summary>差分1行分。</summary>
Public Class DiffItem
    Public Property Kind As DiffKind
    Public Property Key As String = ""
    Public Property OldSource As String = ""
    Public Property NewSource As String = ""
    Public Property OldTranslation As String = ""
    Public Property HasOldTranslation As Boolean
    Public Property ResultTranslation As String = ""
    Public Property Note As String = ""
    Public Property PlaceholderWarning As String = ""

    Public ReadOnly Property KindLabel As String
        Get
            Select Case Kind
                Case DiffKind.Added : Return "追加"
                Case DiffKind.Changed : Return "変更"
                Case DiffKind.Removed : Return "削除"
                Case Else : Return "変更なし"
            End Select
        End Get
    End Property
End Class

''' <summary>差分比較の結果全体。</summary>
Public Class DiffResult
    Public Property Items As New List(Of DiffItem)

    Public Function CountOf(kind As DiffKind) As Integer
        Return Items.Where(Function(i) i.Kind = kind).Count()
    End Function

    Public ReadOnly Property AddedCount As Integer
        Get
            Return CountOf(DiffKind.Added)
        End Get
    End Property

    Public ReadOnly Property ChangedCount As Integer
        Get
            Return CountOf(DiffKind.Changed)
        End Get
    End Property

    Public ReadOnly Property RemovedCount As Integer
        Get
            Return CountOf(DiffKind.Removed)
        End Get
    End Property

    Public ReadOnly Property UnchangedCount As Integer
        Get
            Return CountOf(DiffKind.Unchanged)
        End Get
    End Property

    ''' <summary>要確認(原文変更・既訳なし等)の件数。</summary>
    Public ReadOnly Property NeedsReviewCount As Integer
        Get
            Return Items.Where(Function(i) i.Note.Contains("要確認")).Count()
        End Get
    End Property
End Class
