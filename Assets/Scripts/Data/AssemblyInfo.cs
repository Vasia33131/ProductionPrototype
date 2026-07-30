using System.Runtime.CompilerServices;

// Редакторские инструменты и тесты наполняют ассеты данными напрямую,
// не открывая изменяемое API в рантайме.
[assembly: InternalsVisibleTo("Production.Editor")]
[assembly: InternalsVisibleTo("Production.Tests")]
