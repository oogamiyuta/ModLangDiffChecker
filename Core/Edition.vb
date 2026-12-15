''' <summary>エディション情報。無料版リポジトリでは有料版コードを含めない。</summary>
Public Module Edition
    Public Const ProductName As String = "MOD言語差分チェッカー"
    Public Const IsPro As Boolean = False
    Public ReadOnly Property EditionName As String
        Get
            Return If(IsPro, "有料版", "無料版")
        End Get
    End Property
    Public ReadOnly Property Title As String
        Get
            Return $"{ProductName} ({EditionName})"
        End Get
    End Property
End Module
