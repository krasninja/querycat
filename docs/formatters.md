# Formatters

"Formatters" are special kind of objects (of type `IRowsFormatter`) that contain the logic of data parsing.

| Name and Description |
| --- |
| `auto(): object<IRowsFormatter>`<br /><br /> Tries to detect formatter by testing well-known patterns. |
| `clef(): object<IRowsFormatter>`<br /><br /> Compact log event formatter (CLEF). |
| `csv(has_header?: boolean): object<IRowsFormatter>`<br /><br /> Comma separated values (CSV) format. |
| `iisw3c(): object<IRowsFormatter>`<br /><br /> IIS W3C log files formatter. |
| `grok(pattern: string, append_unmatched?: boolean): object<IRowsFormatter>`<br /><br /> Grok expression formatter. When `append_unmatched` is true, lines that do not match the pattern are appended to the previous row (multiline log entries). |
| `json(): object<IRowsFormatter>`<br /><br /> JSON formatter. |
| `ltsv(): object<IRowsFormatter>`<br /><br /> Labeled Tab-separated Values (LTSV) formatter. |
| `regex(pattern: string, flags?: string, append_unmatched?: boolean): object<IRowsFormatter>`<br /><br /> Regular expression formatter. When `append_unmatched` is true, lines that do not match the pattern are appended to the previous row (multiline log entries). |
| `text_line(): object<IRowsFormatter>`<br /><br /> Text line formatter. |
| `tsv(has_header?: boolean): object<IRowsFormatter>`<br /><br /> Tab separated values (TSV) format. |
| `xml(): object<IRowsFormatter>`<br /><br /> XML formatter. |
