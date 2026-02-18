Imports System.Text.Json.Serialization

Namespace Models
    Public Class ReportExecutionResult
        <JsonPropertyName("menuNumber")>
        Public Property MenuNumber As String = String.Empty

        <JsonPropertyName("reportCode")>
        Public Property ReportCode As String = String.Empty

        <JsonPropertyName("reportName")>
        Public Property ReportName As String = String.Empty

        <JsonPropertyName("query")>
        Public Property SqlQuery As String = String.Empty

        <JsonPropertyName("columns")>
        Public Property Columns As IReadOnlyList(Of String) = Array.Empty(Of String)()

        <JsonPropertyName("rows")>
        Public Property Rows As IReadOnlyList(Of IReadOnlyList(Of String)) = Array.Empty(Of IReadOnlyList(Of String))()

        <JsonPropertyName("truncated")>
        Public Property Truncated As Boolean

        <JsonPropertyName("maxRows")>
        Public Property MaxRows As Integer
    End Class
End Namespace
