using System.Security.Principal;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ImapAttachmentExtractor.Scheduling;

public sealed class WindowsTaskInstaller
{
    private static readonly XNamespace TaskNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private readonly IProcessRunner _processRunner;
    private readonly string _userSid;

    public WindowsTaskInstaller(IProcessRunner processRunner, string? userSid = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _userSid = new SecurityIdentifier(
            userSid ?? WindowsIdentity.GetCurrent().User?.Value
                ?? throw new InvalidOperationException("The current Windows user SID could not be determined.")).Value;
    }

    public async Task InstallAsync(string executablePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var fullExecutablePath = Path.GetFullPath(executablePath);
        if (!File.Exists(fullExecutablePath))
        {
            throw new FileNotFoundException("The background executable was not found.", fullExecutablePath);
        }

        var taskXml = CreateTaskXml(fullExecutablePath);
        var xmlPath = Path.Combine(Path.GetTempPath(), $"ImapAttachmentExtractor-{Guid.NewGuid():N}.xml");
        try
        {
            using (var writer = XmlWriter.Create(xmlPath, new XmlWriterSettings { Encoding = Encoding.Unicode, Indent = true }))
            {
                taskXml.Save(writer);
            }

            await RunAndEnsureSuccessAsync(
                ["/Create", "/TN", TaskName, "/XML", xmlPath, "/F"], cancellationToken);
        }
        finally
        {
            if (File.Exists(xmlPath))
            {
                File.Delete(xmlPath);
            }
        }
    }

    public Task RemoveAsync(CancellationToken cancellationToken) =>
        RunAndEnsureSuccessAsync(["/Delete", "/TN", TaskName, "/F"], cancellationToken);

    private string TaskName => $"ImapAttachmentExtractor-{_userSid}";

    private XDocument CreateTaskXml(string executablePath)
    {
        XElement Element(string name, object value) => new(TaskNamespace + name, value);

        return new XDocument(
            new XDeclaration("1.0", "UTF-16", null),
            new XElement(TaskNamespace + "Task",
                new XAttribute("version", "1.2"),
                new XElement(TaskNamespace + "Triggers",
                    new XElement(TaskNamespace + "TimeTrigger",
                        new XElement(TaskNamespace + "Repetition",
                            Element("Interval", "PT15M"),
                            Element("StopAtDurationEnd", "false")),
                        Element("StartBoundary", DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)),
                        Element("Enabled", "true")),
                    new XElement(TaskNamespace + "LogonTrigger",
                        Element("Enabled", "true"),
                        Element("UserId", _userSid))),
                new XElement(TaskNamespace + "Principals",
                    new XElement(TaskNamespace + "Principal", new XAttribute("id", "Author"),
                        Element("UserId", _userSid),
                        Element("LogonType", "InteractiveToken"),
                        Element("RunLevel", "LeastPrivilege"))),
                new XElement(TaskNamespace + "Settings",
                    Element("MultipleInstancesPolicy", "IgnoreNew"),
                    Element("DisallowStartIfOnBatteries", "false"),
                    Element("StopIfGoingOnBatteries", "false"),
                    Element("StartWhenAvailable", "true"),
                    Element("Enabled", "true"),
                    Element("ExecutionTimeLimit", "PT1H")),
                new XElement(TaskNamespace + "Actions", new XAttribute("Context", "Author"),
                    new XElement(TaskNamespace + "Exec", Element("Command", executablePath)))));
    }

    private async Task RunAndEnsureSuccessAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync("schtasks.exe", arguments, cancellationToken);
        if (result.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            throw new IOException($"schtasks.exe failed for task '{TaskName}' with exit code {result.ExitCode}: {details}".TrimEnd());
        }
    }
}
