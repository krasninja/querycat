# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `auto` formatter that parses the following log formats: syslog, apache_access, apache_error, nginx_access, nginx_error, log4j, logback, nlog, serilog, python. Multiline entries (like stack traces) are appended to the previous record.
- OAuth2: when the token response has no `expires_in`, the access token is decoded as JWT and its `exp` claim is used as the token expiration time.

### Fixed

- Referencing the same CTE (WITH clause element) more than once.
- CTEs defined before a top-level UNION/EXCEPT/INTERSECT (`WITH ... SELECT ... UNION SELECT ...`) were not visible to the query branches.
- Parameters passed to `RunAsync` were resolved as NULL in SELECT expressions when the rows were read after the call.

## [0.20.2] - 2026-12-09

### Added

- `CannotFindIndexException` (derived from `CannotFindIdentifierException`) is thrown by `DefaultObjectSelector` with `ThrowIfIndexNotFound` when an item cannot be found by index or key.
- `DefaultObjectSelector.ThrowIfNullInPath` option to throw `CannotResolveNullObjectException` (derived from `CannotFindIdentifierException`) when the start object or the object in the middle of the path is NULL.
- Improve Grok dates parsing.
- Grok `HTTPDERROR_DATE` pattern.

### Fixed

- `DefaultObjectSelector` returns NULL for NULL in the middle of the path instead of failing internally with `InvalidOperationException`.
- `SET` with NULL in the middle of the object path (`set user.Address.City := 'x'` where `Address` is NULL) silently changed the intermediate property instead of failing.

### Removed

- Drop .NET 8 support. `QueryCat` NuGet packages now target .NET 10 and .NET 11 only.

## [0.20.1] - 2026-11-27

### Added

- Column attributes.
- Add functions "array_to_string", "_function_args".
- Add function "repeat".
- MCP server (`qcat mcp`) with stdio and HTTP transports, supports MCP protocol versions 2026-07-28, 2025-11-25 and 2025-06-18.
- "date_trunc" and "date_part" support week interval.
- Initial plugin authentication infrastructure.
- Configurable OAuth2 redirect loopback host/path and refresh token endpoint/parameter for plugins.
- `DisablePkce` auth provider option to turn off PKCE in OAuth2 authorization code flow.
- `TokenValidateUrl` auth provider option to validate the stored token with the remote service before the first use.
- Configuration options `qcat options get|set|unset` and `qcat plugin options [plugin]` commands.
- Install scripts: `scripts/install.sh` for Linux/macOS and `scripts/install.ps1` for Windows, see the README installation section.
- `--web-proxy` option for HTTP, HTTPS and SOCKS proxies, with authentication and plugin proxy support.
- Install plugin directly from a web URL.
- AI answer agents management commands `qcat agent list|get|set`.

### Changed

- .NET 11 upgrade.
- Improve "to_json" function.
- `_ANSWER_AGENT` variable, the default answer agent is now resolved from the config `__ai_agent` key.
- ClassRowsFrameBuilder.AddKeyColumn now adds the new column if it was not previously added.
- Plugin config storage keys are prefixed with the plugin name.
- Extended column attributes detection: more identifier column names are recognized ("uuid", "guid", "pk", "event_id", etc.) and more timestamp column names ("time", "date", "datetime", "ts", "@timestamp", "event_time", "occurred_at", "logged_at", etc.). Names are matched ignoring case and separators ("createdAt", "created-at", "created_at"). The "@id" attribute is set only if sample values are unique, "@ts" is set on a single, most specific column, and attributes already provided by the input are kept.
- Plugin rows inputs are read in batches of up to 100 rows (capped by the query limit) instead of one row per request; UPDATE and DELETE targets are still read row by row.
- New "@trace" column attribute for correlation columns ("trace_id", "span_id", "request_id", "correlation_id", "session_id", etc.).

## [0.19.0] - 2026-10-10

### Fixed

- Inconsistent ordering when an `ORDER BY` column contains several null values.
- Improve parser handling in ambiguity paths.
- Fix WebServer bugger leaks, query processing improvements.
- Reduce memory usage for GreaterOrEquals, LessOrEquals, NotEquals, Subtract operations.
- Improve Window functions support.
- Obsolete plugins clean up.
- "row_number()" now respects ORDER BY inside the OVER clause.
- "avg()" returns correct values and types for numeric, interval and timestamp arguments.
- "first_value()" returns NULL when the first row's value is NULL.
- Fix and improve "generate_series()" function.
- Assembly plugins host: a broken plugin no longer stops loading of other plugins, native libraries cached fixes, Windows native library lookup is fixed.
- JsonInput types detection.
- JsonOutput supports objects and arrays.
- XmlInput, XmlOutput improvements.
- Run rc.sql from application config directory.
- Overall bugfixes and improvements.

### Changed

- CannotSetValueException is thrown if value cannot be set with SET expression.
- [Breaking] Plugins protocol changes.
- [Breaking] `ICursorRowsIterator` `Position`, `TotalRows` and `Seek` use `long` instead of `int`.

## [0.17.5] - 2026-07-31

### Fixed

- CacheStream buffer allocate problem.

### Added

- Simple function polymorphism for plugin functions.

## [0.17.4] - 2026-06-04

### Added

- Add syntax for arrays and maps.

### Changed

- Minor internal improvements.
- Improve AsyncUtils.

## [0.17.3] - 2026-02-02

### Added

- Add LTSV formatter.

### Changed

- Misc code updates and improvements.

## [0.17.1] - 2025-12-05

### Changed

- Update Grok patterns.
- Upgrade to .NET 10.

### Fixed

- Fix Grok column type calculation.
- Set file open share mode to read/write.

### Added

- Add prepare statements support.

## [0.16.1] - 2025-10-02

### Added

- Add 'key_operators' column to schema output.
- Allow to compare Numeric and Float types.

### Fixed

- Fix IS NOT NULL operation priority.

## [0.16.0] - 2025-09-16

### Added

- Add function "regexp_split_to_table".
- Add "indent" field into "json" function.
- Web server can parse multipart/form-data.
- "date_trunc" functions supports month field.

### Changed

- Thrift API.

## [0.15.0] - 2025-07-13

### Added

- New table output layout SolidTable.
- Allow to use table layout and separator options for other commands.
- Add raw formatter "raw_fmt".
- Add "skip-if-no-columns" option.

### Fixed

- Bugfixes, performance improvements.

### Changed

- Pre-read 10 rows to analyze columns from JSON, CLEF files.

## [0.14.0] - 2025-06-15

### Added

- Add Compact Log Event Format (CLEF) formatter.
- Add functions "delay_input", "delay_output", "to_base64", "from_base64".
- Add "call" command.
- Initial implementation of inputs with references to other columns.
- Project icon.

### Fixed

- Postpone thread start in "buffer_input", "buffer_output".
- Other improvements.

## [0.13.0] - 2025-05-06

### Added

- Initial implementation of Delete command.
- Add functions "cache_input", "blob_from_file", "date_add".
- Extended support for BLOBs.
- Allow to set the list of allowed commands to execute.

### Changed

- "Declare" command does not need type statement anymore.

### Fixed

- Improve Update command support.
- Minor bugfixes.

### Removed

- Remove VariableResolving and VariableResolved events.

## [0.12.1] - 2025-03-16

### Added

- Add functions "buffer_input", "buffer_output", "json_array_elements".
- Support "IRowsFormatter" for Thrift plugins system.
- Add option "overwrite" to "plugin install" command.

### Fixed

- Improve and bugfix Thrift plugins support.
- Do not load plugin proxy if it already exists.

## [0.11.0] - 2025-02-17

### Added

- Initial implementation of plugins native libraries loading.
- Add new option PreventConcurrentRun.
- Add functions "retry_input", "retry_output" and "parallel_output".

### Changed

- Make IObjectSelector async.

### Removed

- Remove ConcurrencyLevel option.
- Remove SubRip formatter.

## [0.10.0] - 2025-01-28

### Changed

- Refactor functions manager interface.

### Added

- Initial async functions support.
- Add new Unset method for rows input keys.

### Fixed

- Various bugfixes.

## [0.9.0] - 2025-01-07

### Changed

- Upgrade to .NET 9.0.
- Install plugins proxy on any plugin install.
- Introduce async interfaces instead of Sync. Use AsyncEnumerableRowsInput instead of FetchRowsInput.

### Added

- New GetVariable and SetVariable Thrift methods.
- Allow to specify several plugin directories with separator (f.e. "--plugin-dirs=~/dir1:~/dir2").

### Fixed

- Support "Select alias.* from x" pattern.
- Integer parse overflow.
- Return non-zero exit code on error.
- Support keys set construction for "x in (select 1 union select 2)" case.

## [0.8.0] - 2024-11-10

### Changed

- Show error if there is invalid column in "EXCEPT" clause of "SELECT" command.
- Replace "FunctionCallInfo" by "IExecutionThread" in function signature.
- Minor improvements and optimizations.

## [0.7.0] - 2024-09-12

### Added

- Initial implementation of completion system.

### Changed

- New plugins system. Now, the special plugin proxy should be used to load plugins.

### Fixed

- Minor performance optimizations and bugfixes.
- Improve strings concatenation with other types.

### Added

- Add MaxRecursionDepth option.

### Fixed

- Fix index property access in DefaultObjectSelector.

## [0.6.9] - 2024-08-06

### Added

- Support FORMAT block for SELECT * INTO construction.
- Export to CSV and clipboard in web UI.
- Add function "json_array_length".

### Changed

- Update JSON Path package.
- Extent aggregate functions type's support.

### Fixed

- Unquote return of JSON functions "json_query" and "json_value".
- Fix GROUP BY reset bug.
- Possible concurrency problem in Run method.

## [0.6.7] - 2024-06-04

### Added

- Allow to evaluate filter on object expressions lists "users[? @.Name='John' ].Phone".
- Try to run "rc.sql" from the working directory.
- Add "except" keyword for "select" command.

### Fixed

- Fix object expressions wrong operation apply.
- Allow to specify simple expressions in FROM block.
- Fix incorrect schema detection bug with gzip files.
- Improve Thrift plugins support

### Removed

- Remove "object_query" function.

## [0.6.4] - 2024-05-20

### Added

- Initial implementation of IF command.
- Allow to order by column number.
- Allow to set up application culture "Application.Culture".

### Fixed

- Improve object selector.
- Allow to call execution thread Run recursively.

### Changed

- Refactor and update objects selector logic.

## [0.6.1] - 2024-05-14

### Added

- Show different icons for different files types in Web UI.

### Fixed

- Improve object selector.

## [0.6.0] - 2024-04-30

### Added

- Initial objects expressions support.
- Allow to use Add operator with strings. Implicit conversion from integer, float and numeric types when concat with string.
- Add "Enter" and "Q" keys to processing in "follow" mode.
- Add "tail" option.
- Experimental AST cache.

### Changed

- Change the way how quote columns. Now, instead of [] use "". Only '' can be used for string literals.

### Fixed

- Improve memory usage for web server partial ranges requests.

## [0.5.5] - 2024-03-27

### Added

- Add "Call" command to execute functions.
- Add "timeout" option.
- Unescape support for octet and hex numbers.

### Fixed

- Fix inner join bug on CTE.

## [0.5.4] - 2024-02-28

### Added

- Safe mode.
- Allow web UI access restriction by available IPs slots count.
- Support file URI scheme.

### Fixed

- Avoid double plugins loading.

## [0.5.3] - 2024-01-30

### Added

- Add breadcrumbs in files UI, overall web UI improvements.
- Add schema and reset web UI buttons.
- Allow restricting web UI access by IP addresses.

### Fixed

- Cannot apply expressions on "row_number" column.
- Fix files download 404 problem on Windows.
- Fix "size_pretty" function format.
- Fix the bug when 'q' press doesn't close the app.
- Other minor fixes.

## [0.5.0] - 2023-12-31

### Added

- Use Native AOT compilation mode. It reduces file size and startup time.
- Migration to Thrift plugins system.
- Support hexadecimal numbers parsing.
- Initial Grok patterns support.
- Log web server queries, update dependencies.
- Add new table output style "Table2".
- Support library plugins.
- Add "ls_dir" function.
- Add glob pattern to search thru all directories. For example, "select * from '/home/user/**/*.txt'".
- Resolve '~' to user home directory.
- Implement simple HTTP files server (beta).

### Fixed

- Fix using aliases with tables from variables.

## [0.4.14] - 2023-11-15

### Added

- Initial "follow" mode implementation.
- Add regular expressions formatter "regex".

### Fixed

- JsonInput now produces warning on parse error instead of crash.
- Minor fixes and improvements.

## [0.4.12] - 2023-09-25

### Added

- Add "generate_series()" function.
- Add aliases for types integer (int, int8), float (real), numeric (decimal), boolean (bool) and string (text).

### Fixed

- Fix description column text for "_functions()" function output.

### Changed

- Use ZIP format for Windows target.

## [0.4.11] - 2023-08-31

### Added

- Move IISW3C formatter and input back from plugin to core.
- Add SubRip (.srt) files formatter.
- Add functions "string_to_table", "regexp_replace".
- Allow to use subqueries with IN clause.

### Fixed

- Create directory for file if it is not exists.
- "_functions" doesn't work correctly for formatters.

### Changed

- Improved Thrift plugins support system.
- Various refactorings to improve system modularity.

## [0.4.8] - 2023-07-30

### Changed

- Refactor query context.
- Refactor plugins subsystem.

### Fixed

- Fix log files parse.

## [0.4.7] - 2023-06-26

### Added

- Add "--no-header", "--float-format" command line arguments.
- Add "NoSpaceTable" output style.
- Support strings unescape.
- Add more arguments to function "csv".
- Allow to pass arguments to formatters. Example: "SELECT * FROM '1.csv??has_header=false'".
- Add JSON path argument to function "json".

### Fixed

- Fix file parsing without a new line at the end.
- Function arguments are case insensitive.

## [0.4.5] - 2023-05-29

### Added

- Ability to pass variables as command line arguments (`qcat --var size=10`).
- Support "yyMMdd", "yyyyMMdd" timestamp formats.

### Fixed

- Alias is not taken into account in "SELECT * FROM (VALUES (...), ...) AS a" expression.
- Fix limit-offset order in Fetcher.
- Fix async utils problem in case of exception.
- Fix incorrect empty cache reuse bug.
- Process double quotes on strings.
- Improve XML XPath support.
- Fix distinct method for all columns.
- Minor improvements.

## [0.4.0] - 2023-04-30

### Added

- Initial implementation of Update and Insert commands.
- Add function Self.

### Fixed

- Correct processing names with aliases (like "tbl.[col]").
- DsvInput reset if it has header.

### Changed

- Class renames: ClassEnumerableInput to FetchInput, ClassEnumerableInputFetch to Fetcher.
- Change logger to Microsoft.Extensions.Logging.

## [0.3.5] - 2023-03-26

### Added

- Support SIMILAR TO statement.
- Paginator now handles keys press. "A" to show all, "Q" to exit.
- Initial implementation of "string_agg", "first_value" and "last_value" aggregate functions.
- Add math "ln", "log", "asin", "acos", "atan" functions.
- Add "object_query", "_size_pretty", "_timezone_names" functions.
- Add string functions "starts_with", "split_part", "regexp_count", "regexp_substr".
- Allow to read/write from/to gzip archives.
- Add "VALUES", "AT TIME ZONE" clauses.
- Add "analyze-rows", "columns-separator", "disable-cache" options.

### Changed

- "More" keyword is cleared on every page request.
- Improve cache support.

### Fixed

- Fix files buffer reading handle.

## [0.3.0] - 2023-02-24

### Added

- New "chr" string function.
- Add JSON functions: "is_json", "json_query", "json_value", "to_json", "json_exists".
- Add "date_trunc" function.
- Initial implementation of recursive CTE.
- Make AS keyword optional for alias.
- HTTP server now has simple web UI.
- HTTP server supports CORS origin and basic authentication.
- Add "DAYOFYEAR", "WEEKDAY" timestamp parts.
- Initial implementation of XML formatter (input and output).
- Initial implementation of Window functions.

### Changed

- SQL planner refactoring, fixed various cases where columns name resolve did not work.

### Fixed

- Columns input prefetcher didn't work in some cases.
- COUNT produced NULL result on empty dataset.
- Lot of various fixes and improvements.

## [0.2.0] - 2023-01-13

### Added

- Initial plugins support.
- New commands: Declare, Set.
- Add new features to Select command: CTE (common table expressions), joins (inner, left, outer), order by nulls first/last,
case switch, distinct on, union, intersect, except.
- Implement 3VL compare logic.
- Add hash functions: "md5", "sha1", "sha256", "sha384", "sha512".
- Update logging output (migrated to Serilog library).
- Support bootstrap script "rc.sql".
- Add "quote_strings" param to csv and tsv functions.
- Add "uuid" function that generates UUID.
- Add "_typeof" function.
- Allow to override auto-detected type by Cast.
- Allow to use with shebang.
- Show the line and position where syntax error occurs.
- Add "nop" function.

### Fixed

- Various Select command improvements and fixes.
- Documentation fixes.
- Cache logic fixes.

### Changed

- The IIS W3C logs parser was moved into a plugin. Take a look at "QueryCat.Plugins.Logs" plugin.
- Improve Interval type support.

## [0.1.0] - 2022-11-17

### Added

- This is the first pre-production release of the tool. For now, it is able to parse CSV and JSON files and do simple SQL queries. As an additional feature, it can parse IISW3C logs.
