# CrossApp

### Інваріанти доменної моделі (Лабораторна 4)
1. Ідентифікатори сутностей та ключові поля не можуть бути порожніми (`ArgumentException`).
2. Неможливо видати примірник, який вже перебуває на руках у читача (`InvalidOperationException`).
3. Дата повернення книги не може бути раніше дати її видачі (`ArgumentOutOfRangeException`).
4. Неможливо повторно закрити вже закриту видачу (`InvalidOperationException`).

### Сервісний шар і сховища (Лабораторна 5)
- **Інтерфейс**: `IBookStore`
- **Реалізації**:
  - `InMemoryBookStore` — сховище в оперативній пам'яті на базі словника.
  - `FileBookStore` — файлове сховище (JSON) з кешуванням у пам'яті.
  - `CachingBookStore` — декоратор над сховищем для локального кешування.
- **Сервіс**: `LendingService` — залежить виключно від абстракції `IBookStore` (ручний DI через первинний конструктор).
- **Фабрика**: `StoreFactory` — створює та конфігурує сховище на основі аргументів CLI (`--file`).

### Доменні події та делегати (Лабораторна 6)
- **Події домену**:
  - `BookChangeKind`: `BookAdded`, `CopyIssued`, `CopyReturned`.
  - `BookChangedEventArgs`: клас даних події (`CopyId`, `Kind`, `ReaderId`, `DueDate`, `At`).
- **Публікація подій**: `LendingService.Changed` (`event EventHandler<BookChangedEventArgs>?`), подія піднімається безпечно через `?.Invoke(...)` виключно після успішної зміни стану (якщо інваріант викинув виняток — подія не генерується).
- **Підписники у Cli**:
  - Локальний метод `OnLibraryChanged`: виводить подію у консоль та записує у лог-файл `logs/app.log`.
  - Лямбда-вираз із замиканням: рахує загальну кількість подій (`changes++`).
  - Продемонстровано відписку (`service.Changed -= OnLibraryChanged`), після чого локальний метод перестає реагувати, а лічильник продовжує фіксувати події.
- **Делегат Func**: метод `service.FindAll(Func<BookCopy, bool> predicate)` для фільтрації сутностей без прив'язки до внутрішнього сховища.

#### Додаткові завдання (Лабораторна 6)
1. **Інтерфейс `INotificationSink`**:
   - Контракт `INotificationSink` з методом `Notify(string message)` у `Core/Abstractions`.
   - Реалізації `ConsoleSink` та `FileSink` у `Cli/Notifications`.
   - Передається в `LendingService` через конструктор (ручний DI).
   - *Порівняння з подіями*: Події реалізують патерн Observer з динамічною підпискою (`+=`/`-=` кількох підписників без знання сервісу про них). Приймач `INotificationSink` є явною залежністю сервісу, що передається під час створення (жорсткіший зв'язок, фіксований адресат, складно динамічно масштабувати на багатьох слухачів без Composite-обгортки).
2. **`Action<string>` у методі імпорту**:
   - `BookCsvImporter.Load(string path, Action<string>? onSkippedLine = null)` приймає делегат зворотного виклику для негайного звітування про пропущені рядки (порожні, коментарі `#`, заголовок) або помилкові записи.

### Звіти через LINQ (Лабораторна 7)
Уся логіка звітів зосереджена в `Core/Reports/ReportService`: методи приймають `IEnumerable<T>` і повертають `IReadOnlyList<DTO>` (record-и `BookLine`, `ReaderLine`, `OverdueLine`, `GroupSummary`, `ReaderActivity`), а не доменні сутності. `Program.cs` лише викликає звіти й друкує результат — у ньому немає жодного `Where`/`GroupBy`. Дані для звітів беруться з `Core/SampleData` (18 видань у 5 жанрах, 84 примірники, 8 читачів, 17 видач).

| Метод | Питання, на яке відповідає | Оператори |
|---|---|---|
| `TopReaders(loans, n)` | Хто з читачів має найбільше видач? | `GroupBy`, `Select`→DTO, `TopBy` (`OrderByDescending`+`ThenBy`+`Take`) |
| `TopBooks(books, n)` | Яких видань найбільше примірників? | `TopBy`, `Select`→DTO |
| `ScarceBooks(books, threshold)` | Яких видань замало (менше N примірників)? | `Where`, `OrderBy`+`ThenBy`, `Select`→DTO |
| `Overdue(loans, today)` | Які видачі прострочені (`DueDate < сьогодні`)? | `Where`, `OrderBy`+`ThenBy`, `Select`→DTO |
| `ByGenre(books)` | Як видання розподіляються за жанрами? | `GroupBy` (`OrdinalIgnoreCase`), `Count`, `Sum`, `OrderByDescending`+`ThenBy` |
| `Totals(books)` | Скільки всього видань/примірників, середнє та максимум? | `ToList`, `Sum`, `Average`, `Max` + перевірка на порожнечу |

Фрагмент групування з проєкцією:
```csharp
public static IReadOnlyList<GroupSummary> ByGenre(IEnumerable<Book> source) =>
    source.GroupBy(b => b.Genre, StringComparer.OrdinalIgnoreCase)
          .Select(g => new GroupSummary(g.Key, g.Count(), g.Sum(b => b.Copies)))
          .OrderByDescending(s => s.TotalCopies).ThenBy(s => s.Key, StringComparer.Ordinal)
          .ToList();
```

Підкоманди (`dotnet run --project src/Cli -- <команда>`): `report-top`, `report-books`, `report-low`, `report-overdue`, `report-groups`, `report-sum`, `report-demo`, а також `report-readers`, `report-query`, `report-bench` (додаткові) і `events` (демо лабораторної 6). Прапорець `--empty` підставляє порожні джерела: усі звіти відпрацьовують без винятку. Прапорець `--file` не сприймається як назва звіту.

#### Відкладене виконання (`report-demo`)
`DeferredExecutionDemo.Run` будує запит `source.Where(b => b.Copies < 3)`, але в цей момент жоден елемент не перевіряється — створюється лише опис запиту. Запит виконується щоразу, коли його перебирають: під час `Count()` або `ToList()`. Тому перший `Count()` дає **3** (Фундація, 451° за Фаренгейтом, Лісова пісня), а після `source.Add(...)` другий `Count()` проходить список заново, бачить нове видання з 1 примірником і повертає **4**. `ToList()` фіксує результат у знімку: після `source.Clear()` у знімку лишається **4** елементи, а той самий запит дає **0**. У звітах `ReportService` кожен ланцюжок закінчується `ToList()`, тому запит виконується рівно один раз — у момент виклику методу звіту.

#### Додаткові завдання (Лабораторна 7)
1. **GroupJoin** — `ReportService.ReadersActivity(readers, loans)` з'єднує читачів із видачами за `ReaderId` і проєктує в `ReaderActivity` (усього видач і скільки на руках). На відміну від `Join`, `GroupJoin` залишає читача навіть без видач (`R-008` з нулями). Команда `report-readers`.
2. **Метод-розширення** — `EnumerableExtensions.TopBy<T>(this IEnumerable<T>, Func<T,int> key, Func<T,string> tieBreaker, int n)`: сортування за спаданням ключа, другий ключ `Ordinal`, `Take(n)`. Використовується у `TopReaders` і `TopBooks`. Другий ключ є обов'язковим параметром, щоб жоден топ-N не втратив стабільність.
3. **Синтаксис запитів** — `ReportService.ByGenreQuery` (команда `report-query` перевіряє `SequenceEqual` з `ByGenre` → `True`):
   ```csharp
   from book in source
   group book by book.Genre.ToUpperInvariant() into g
   let key = g.First().Genre
   let total = g.Sum(b => b.Copies)
   orderby total descending, key
   select new GroupSummary(key, g.Count(), total)
   ```
   *Порівняння*: синтаксис запитів добре читається, коли в центрі групування (`group … into g`, `let` для проміжних значень замість повторного `g.Sum`). Але `group by` не приймає `StringComparer`, тож для злиття «Поезія»/«поезія» довелося нормалізувати ключ і брати назву з першого елемента групи; `orderby` теж порівнює рядки за культурою, а не `Ordinal`. Методний ланцюжок коротший, читається зліва направо і дає повний контроль над компараторами, тому в основних звітах лишився саме він.
4. **Stopwatch на 100 000 записах** (`report-bench`, `SampleData.Generate(100_000)`, середнє з 5 запусків після прогріву, .NET 10, Apple Silicon):

   | Варіант | Рядків | Час, мс |
   |---|---|---|
   | Ланцюжок без `ToList` у середині | 15 046 | ~3.7 |
   | `ToList` після кожного кроку | 15 046 | ~3.5 |
   | `OrderBy` до `Where` (типова помилка) | 15 046 | ~28.5 |
   | `ByGenre` (синтаксис методів) | 5 | ~7.5 |
   | `ByGenreQuery` (синтаксис запитів) | 5 | ~11.3 |

   Проміжні `ToList` тут майже нічого не змінюють: `OrderBy` — буферизувальний оператор і все одно копіює всю послідовність у пам'ять, а список після `Where` має відомий розмір, тож наступні кроки виділяють буфери точного розміру (різниця в межах ~5 %). Вирішальним є порядок операторів: якщо сортувати до фільтра, `OrderBy` сортує всі 100 000 елементів замість ~15 000, і це в ~8 разів повільніше. Варіант із синтаксисом запитів повільніший через `ToUpperInvariant()` (новий рядок на кожен елемент) і `let`, які компілятор розгортає в додаткові `Select` з анонімними типами.


### async/await, скасування, доменні винятки, unit-тести (Лабораторна 8)

#### Нові файли
| Файл | Призначення |
|---|---|
| `src/Core/DomainException.cs` | Власний виняток для бізнес-правил |
| `src/Core/Abstractions/IBookImporter.cs` | Асинхронний контракт імпорту (`Task<IReadOnlyList<BookCopy>>`) |
| `src/Core/Abstractions/IAsyncBookImporter.cs` | Потоковий контракт (`IAsyncEnumerable<BookCopy>`) |
| `src/Core/Import/JsonBookImporter.cs` | Реалізація через `FileStream(useAsync: true)` + `JsonSerializer.DeserializeAsync` |
| `src/Core/Import/JsonStreamingImporter.cs` | Потокова реалізація з `yield return` та `[EnumeratorCancellation]` |
| `tests/Core.Tests/` | Проєкт xUnit (посилається лише на `Core`) |

#### Зміни у `LendingService`
- `ImportAsync(IBookImporter, path, CancellationToken)` — зчитує всі записи, потім додає.
- `ImportStreamAsync(IAsyncBookImporter, path, IProgress<int>?, CancellationToken)` — `await foreach`, звітує через `IProgress<int>` після кожного доданого запису, ідемпотентний.

#### Класифікація винятків
- `DomainException` — порушення бізнес-правила (повторна видача, невиданий примірник, зіпсований запис у файлі).
- `ArgumentException` — некоректний аргумент методу (порожній ISBN, порожній ID).
- `IOException` / `JsonException` — технічні помилки ФС та серіалізації; проходять наскрізь або загортаються зі збереженням `InnerException`.

#### Тести (`dotnet test` — 14 passed)

| Клас | Тест | Що перевіряє |
|---|---|---|
| `CatalogServiceTests` | `IssueCopy_WhenAlreadyIssued_Throws_AndKeepsState` | `DomainException`, стан незмінний, подія не піднялась |
| `CatalogServiceTests` | `AddBook_RaisesChangedExactlyOnce` | Подія `BookAdded` рівно один раз |
| `CatalogServiceTests` | `AddBook_WithEmptyIsbn_ThrowsArgumentException_AndStoreStaysEmpty` | `ArgumentException`, сховище порожнє |
| `CatalogServiceTests` | `ReturnCopy_WhenNotIssued_ThrowsDomainException` | `DomainException` на повернення невиданого |
| `ImportTests` | `ImportAsync_WhenAlreadyCancelled_Throws` | `OperationCanceledException` при скасованому токені |
| `ImportTests` | `ImportAsync_AddsNewItems_RaisesEventPerItem_AndIsIdempotent` | 2 записи → 2 події; повторний імпорт → 0 |
| `ImportTests` | `LoadAsync_WithInvalidRecord_ThrowsDomainException_WithRecordNumber` | `DomainException` «Запис 2», `InnerException` є `ArgumentException`; тимчасовий файл видаляється в `finally` |
| `ImportTests` | `ImportStreamAsync_AddsNewItems_AndIsIdempotent` | `IAsyncEnumerable`: 2 записи; повторний → 0 |
| `ImportTests` | `ImportStreamAsync_ReportsProgress` | `IProgress<int>` викликається після кожного доданого |
| `ImportTests` | `LinkedTokens_TimeoutCancels_BeforeUserToken` | `CreateLinkedTokenSource`; `timeoutCts` спрацював, `userCts` — ні |
| `ReportServiceTests` | `ScarceBooks_CountsOnlyBelowThreshold` (3×`[Theory]`) | Правильна кількість дефіцитних при різних порогах |
| `ReportServiceTests` | `TopBooks_IsDeterministic` | Детермінований топ-N |

#### Скасування у CLI
```bash
# Звичайний імпорт (Ctrl+C скасовує):
dotnet run --project src/Cli -- import data/sample.json

# Потоковий імпорт з таймаутом 100 мс і IProgress:
dotnet run --project src/Cli -- import-stream data/sample.json --user-timeout-ms=100
```
Вивід при скасуванні: `Імпорт скасовано (таймаут).` або `Імпорт скасовано (Ctrl+C).`

#### Покриття коду (`dotnet test --collect:"XPlat Code Coverage"`)
Загальне покриття `Core`: **27 % рядків, 22 % гілок** (net10.0).
Повністю покриті: `DomainException`, `JsonBookImporter`, `LendingService`, `InMemoryBookStore`, `BookLine`, `EnumerableExtensions`.
Непокриті: `SampleData`, `ReportService` (звіти на 18 книгах), `BookCsvImporter`, `FileBookStore`, `Loan`, `SampleData` — це компоненти, що використовуються лише через CLI-команди (`events`, `report-*`) і не потребують unit-тестів (їхня логіка перевіряється інтеграційно при запуску).

### Шляхи, JSON, конфігурація, secrets (Лабораторна 9)

Домен: **бібліотека** (видання: isbn, title, author, year, copies) + ключ `Library:LoanDays`.

Порядок джерел конфігурації (пізніше перекриває раніше):

`appsettings.json` → `appsettings.{Environment}.json` → user-secrets → змінні `CROSSAPP_*` → аргументи `--Ключ:Підключ=значення`.

Профіль береться з `CROSSAPP_ENVIRONMENT` (за замовчуванням `Development`). Шлях до файлу даних завжди рахується від `AppContext.BaseDirectory`, тому запуск з кореня репозиторію і з `src/Cli` пише в той самий `bin/.../data/items.json`.

#### Профілі

| Профіль | Лог | Дані | Термін видачі |
|---|---|---|---|
| Development (`appsettings.Development.json`) | `Debug` | `data/items.json` відносно каталогу збірки | 14 днів |
| Production (`appsettings.Production.json`) | `Warning` | той самий відносний шлях | 7 днів |

#### Таблиця ключів

| Ключ у JSON | Змінна середовища | Призначення | Де значення |
|---|---|---|---|
| `EnvironmentName` | `CROSSAPP_EnvironmentName` | Ім'я в опціях (профіль файлу — `CROSSAPP_ENVIRONMENT`) | `appsettings.json` |
| `Storage:DataPath` | `CROSSAPP_Storage__DataPath` | Каталог JSON-каталогу | `appsettings.json` |
| `Storage:FileName` | `CROSSAPP_Storage__FileName` | Ім'я файлу (`items.json`) | `appsettings.json` |
| — | `CROSSAPP_DATA_PATH` | Просте перевизначення каталогу (перекриває `Storage:DataPath`) | лише env |
| `Logging:MinimumLevel` | `CROSSAPP_Logging__MinimumLevel` | Мінімальний рівень логу | файл профілю |
| `Library:LoanDays` | `CROSSAPP_Library__LoanDays` | Скільки днів тримають книгу | `appsettings.json` |
| `Integration:ApiKey` | `CROSSAPP_Integration__ApiKey` | Навчальний secret | **лише** user-secrets або env |

`Path.Combine` складає базовий каталог, `DataPath` і `FileName` без літералів `\` чи `/`, тож той самий код працює на Windows і macOS. Абсолютний `DataPath` (зокрема з `CROSSAPP_DATA_PATH`) використовується як є.

Запис каталогу атомарний: `items.json.tmp` + `File.Move(..., overwrite: true)`. Кирилиця пишеться літерами, не `\uXXXX`, через `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`.

#### Команди

```bash
dotnet run --project src/Cli -- export
dotnet run --project src/Cli -- import
dotnet run --project src/Cli -- config
```

`export` зберігає колекцію видань у JSON (якщо файл ще не існує — перші 3 видання з `SampleData`). `import` без шляху читає той самий файл конфігурації; зі шляхом `data/sample.json` працює асинхронний імпорт примірників з лабораторної 8.

#### Приклади перевизначення

PowerShell:

```powershell
$env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
$env:CROSSAPP_Library__LoanDays = "21"
dotnet run --project src/Cli -- export
dotnet user-secrets list --project src/Cli
```

bash / zsh:

```bash
CROSSAPP_DATA_PATH=/tmp/crossapp-data CROSSAPP_Library__LoanDays=21 \
  dotnet run --project src/Cli -- export

# профіль Production
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config

# аргумент командного рядка (останнє джерело)
dotnet run --project src/Cli -- --Storage:DataPath=/tmp/cli-data export
```

User-secrets (значення не в Git):

```bash
dotnet user-secrets set "Integration:ApiKey" "local-dev-key" --project src/Cli
dotnet user-secrets list --project src/Cli
```

На macOS файл секретів лежить у `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json`. У консолі друкується лише факт наявності й довжина ключа.

