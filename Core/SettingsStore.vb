Imports System.IO
Imports System.Text
Imports System.Text.Json

''' <summary>前回使ったファイルパス等の保存(%AppData%\ModLangDiffChecker\settings.json)。</summary>
Public Class AppSettings
    Public Property OldSourcePath As String = ""
    Public Property NewSourcePath As String = ""
    Public Property OldTranslationPath As String = ""
    Public Property FillWithEnglish As Boolean = True
End Class

Public Module SettingsStore

    Public Function DefaultPath() As String
        Return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ModLangDiffChecker", "settings.json")
    End Function

    Public Function Load() As AppSettings
        Return LoadFrom(DefaultPath())
    End Function

    Public Function LoadFrom(path As String) As AppSettings
        Try
            If Not File.Exists(path) Then Return New AppSettings()
            Dim settings = JsonSerializer.Deserialize(Of AppSettings)(
                File.ReadAllText(path, Encoding.UTF8))
            Return If(settings, New AppSettings())
        Catch
            Return New AppSettings()
        End Try
    End Function

    Public Sub Save(settings As AppSettings)
        SaveTo(settings, DefaultPath())
    End Sub

    Public Sub SaveTo(settings As AppSettings, path As String)
        Dim dir = System.IO.Path.GetDirectoryName(path)
        If Not String.IsNullOrEmpty(dir) Then Directory.CreateDirectory(dir)
        Dim json = JsonSerializer.Serialize(settings,
            New JsonSerializerOptions With {.WriteIndented = True})
        File.WriteAllText(path, json & vbLf, New UTF8Encoding(False))
    End Sub
End Module
