# Grok

Grok is a great way to parse unstructured log data into something structured and queryable.

## Syntax

```
grok(pattern: string): object<IRowsFormatter>
```

## Types

Use the third part of the expression to set a column type: `%{INT:port:int}`. Supported types are `int`, `float`, `datetime` and `str`.

Without an explicit type, some standard patterns are converted automatically:

- integer: `INT`, `POSINT`, `NONNEGINT`, `BASE16NUM`, `YEAR`, `MONTHNUM`, `MONTHNUM2`, `MONTHDAY`, `HOUR`, `MINUTE`, `SECOND`;
- float: `BASE16FLOAT`;
- timestamp: `TIMESTAMP_ISO8601`, `DATE`, `DATE_US`, `DATE_EU`, `DATESTAMP`, `DATESTAMP_RFC822`, `DATESTAMP_RFC2822`, `DATESTAMP_OTHER`, `DATESTAMP_EVENTLOG`, `HTTPDATE`, `HTTPDERROR_DATE`, `SYSLOGTIMESTAMP`.

Values that cannot be converted become `NULL`. Timestamps without a time zone are treated as UTC. `SYSLOGTIMESTAMP` (`Dec  9 14:03:11`) has no year, so the current year is used; if the date is later than today, the previous year is used (for example, December logs read in January).

## Example

**Parse systemd journal**

```
journalctl -o short-iso | qcat "select * from stdin() format grok('%{TIMESTAMP_ISO8601:date} %{HOSTNAME:host} %{PROG:proc}\[%{POSINT:pid}\]: %{GREEDYDATA:message}')"
```

**Parse Apache logs**

```
qcat --var files='./access*.log' --var pattern='%{IPV4:clientip} - - \\[%{DATA:date}\\] "%{DATA:method} %{DATA:uri} %{DATA:protocol}" %{INT:status} %{INT:length} %{QS:ref} %{QS:agent}' "select * from files format grok(pattern)"
```

**Parse nginx logs**

Nginx configuration:

```
log_format  main  '$remote_addr - $remote_user [$time_local] "$request" '
                '$status $body_bytes_sent "$http_referer" '
                '"$http_user_agent" "$http_x_forwarded_for"';
```

Query:

```
qcat query --var pattern='%{IPORHOST:remote_addr} - %{USERNAME:remote_user} \[%{HTTPDATE:time_local}\] "%{DATA:request}" %{INT:status} %{NUMBER:bytes_sent} "%{DATA:http_referer}" "%{DATA:http_user_agent}" "%{DATA:http_x_forwarded_for}"' "select * from '/var/log/nginx/access.log' format grok(pattern)"
```
```
qcat query
"select * from '/var/log/nginx/access.log' format grok('%{IPORHOST:remote_addr} - %{USERNAME:remote_user} \[%{HTTPDATE:time_local}\] \"%{DATA:request}\" %{INT:status} %{NUMBER:bytes_sent} \"%{DATA:http_referer}\" \"%{DATA:http_user_agent}\" \"%{DATA:http_x_forwarded_for}\"')"
```

## Links

- https://www.elastic.co/guide/en/logstash/current/plugins-filters-grok.html
- https://github.com/hpcugent/logstash-patterns/blob/master/files/grok-patterns
