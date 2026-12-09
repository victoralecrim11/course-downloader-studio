using CourseDownloader.Core;
int count = 0;
void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS: " + label); count++; }
void Invalid(Action a, string label) { try { a(); } catch (FormatException) { Check(true, label); return; } throw new Exception(label); }
var course = CourseManifest.FromText("Introdução | https://example.com/a.m3u8\nVariáveis,https://example.com/b.m3u8\nhttps://example.com/c.m3u8", "Curso");
Check(course.Aulas.Count == 3, "TXT: três aulas");
Check(CourseManifest.FileStem(course.Aulas[0]) == "001 - Introdução", "nome e ordem");
Check(course.Aulas[2].Titulo == "Aula 003", "fallback de título");
Check(CourseManifest.SafeName("CON") == "_CON", "nome reservado Windows");
Check(!CourseManifest.SafeName("../x").Contains('/'), "sanitização");
Invalid(() => CourseManifest.FromText("https://example.com/a.m3u8\nhttps://example.com/a.m3u8", "C"), "URL duplicada");
Invalid(() => CourseManifest.FromText("file:///c:/secret.m3u8", "C"), "protocolo inválido");
var sorted = CourseManifest.Validate(new("Curso", "Módulo", [new(2,"B","https://example.com/b.m3u8"),new(1,"A","https://example.com/a.m3u8")]));
Check(sorted.Aulas[0].Ordem == 1, "ordem explícita");
var temp = Path.Combine(Path.GetTempPath(), "course-test-" + Guid.NewGuid());
Directory.CreateDirectory(temp);
try {
  var csv = Path.Combine(temp, "curso.csv");
  File.WriteAllText(csv, "ordem,titulo,url\n2,\"Aula, B\",https://example.com/b.m3u8\n1,Aula A,https://example.com/a.m3u8");
  Check(CourseManifest.Import(csv).Aulas[1].Titulo == "Aula, B", "CSV com vírgula entre aspas");
  var json = Path.Combine(temp, "curso.json");
  File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(sorted));
  Check(CourseManifest.Import(json).Aulas[0].Titulo == "A", "JSON importado");
} finally { Directory.Delete(temp, true); }
await QueueTests.RunAsync(Check);
Console.WriteLine($"{count} testes passaram.");