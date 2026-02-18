Imports System.Text.Json.Serialization

Namespace Models
    Public Class ReportConfigurationItem
        <JsonPropertyName("menuNumber")>
        Public Property MenuNumber As String = String.Empty

        <JsonPropertyName("reportCode")>
        Public Property ReportCode As String = String.Empty

        <JsonPropertyName("reportName")>
        Public Property ReportName As String = String.Empty

        <JsonPropertyName("query")>
        Public Property SqlQuery As String = String.Empty
    End Class
End Namespace
