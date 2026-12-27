using PisPortal.Controllers;
using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Views;

public class DocumentsView(Terminal ui, PortalRules rules, ApplicationController controller)
{
    public void Attach(ApplicationForm form, RequestForDocs? request)
    {
        if (request == null)
        {
            var required = rules.RequiredAtSubmission(form.AppType);
            ui.Write(required.Count == 0 ? "Вложения при подаче необязательны."
                : $"Требуется приложить — {string.Join(", ", required)}.");
        }
        else if (request.RequiredDocType != null) ui.Write($"Нужен новый документ «{request.RequiredDocType}».");

        ui.Write($"PDF, JPG или PNG, до {rules.MaxFileMiB} МБ каждый.");
        int count = ui.Number($"Сколько файлов прикрепить? (0–{rules.MaxFiles})", 0, rules.MaxFiles);
        for (var i = 0; i < count; i++)
        {
            var type = ui.Select("Вид документа", rules.DocumentTypes, kind => kind);
            var path = ui.Ask("Путь к файлу").Trim('"');
            using var stream = File.OpenRead(path);
            if (stream.Length > rules.MaxFileBytes)
                throw new PortalError($"Допускается до {rules.MaxFileMiB} МБ на файл.");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            form.Documents.Add(new Attachment(type, Path.GetFileName(path), bytes));
        }
    }

    public void List(Application app, bool offerDownload)
    {
        if (app.Documents.Count == 0) return;
        ui.Write("Документы");
        var files = app.Documents.OrderBy(d => d.Id).ToList();
        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var origin = file.RequestId == null ? "при подаче" : $"по запросу № {file.RequestId}";
            ui.Write($"  {i + 1}. {file.DocType} — {file.FileName} ({file.FileFormat}), {origin}");
        }
        if (!offerDownload) return;
        while (true)
        {
            var index = ui.Number("Сохранить копию файла (номер или 0 для продолжения)", 0, files.Count);
            if (index == 0) return;
            var document = files[index - 1];
            var bytes = controller.ReadDocument(app.Id, document.FileUrl);
            var folder = ui.Ask("Путь к существующей папке").Trim('"');
            var path = Path.Combine(folder, Path.GetFileName(document.FileName));
            using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            destination.Write(bytes);
            ui.Write($"Файл сохранён — {path}");
        }
    }
}
