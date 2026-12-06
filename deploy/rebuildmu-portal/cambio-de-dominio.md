# Cambio de dominio: peroniamu.duckdns.org -> rebuildmu.duckdns.org

Durante la transición andan los dos nombres (apuntan a la misma IP), así los launchers viejos de los amigos
siguen entrando. Cuando todos tengan el `launcher.config` nuevo se puede dejar de actualizar el viejo.

## 1. Crear el subdominio (navegador)

En https://www.duckdns.org, con la misma cuenta de `peroniamu`, agregar el subdominio `rebuildmu`.
Si está tomado, elegir otro y usarlo en todos los pasos de abajo.

## 2. Actualizar los dos nombres desde la tarea "DuckDNS" (PowerShell como administrador)

```powershell
$t = Get-ScheduledTask -TaskName DuckDNS
$a = $t.Actions[0]
$a.Arguments                      # mirar: tiene que decir domains=peroniamu
$a.Arguments = $a.Arguments -replace 'domains=peroniamu(?!,)', 'domains=peroniamu,rebuildmu'
Set-ScheduledTask -TaskName DuckDNS -Action $a
Start-ScheduledTask -TaskName DuckDNS
Start-Sleep 10; Resolve-DnsName rebuildmu.duckdns.org -Type A; Resolve-DnsName peroniamu.duckdns.org -Type A
```

Las dos IP tienen que ser iguales. DuckDNS acepta varios nombres separados por coma con el mismo token.

## 3. HTTPS de la web (Caddy saca el certificado del nombre nuevo solo)

En `C:\Users\Gabi\OpenMU-master\deploy\all-in-one`:

- Copiar `Caddyfile` y `docker-compose.portal.yml` nuevos desde `deploy/rebuildmu-portal`.
- En `.env` agregar (o cambiar) la línea:
  `PORTAL_DOMAIN=rebuildmu.duckdns.org, peroniamu.duckdns.org`

```powershell
cd C:\Users\Gabi\OpenMU-master\deploy\all-in-one
docker compose -f docker-compose.yml -f docker-compose.override.yml -f docker-compose.portal.yml up -d caddy
docker logs caddy --tail 30          # buscar "certificate obtained successfully" para rebuildmu
```

Probar `https://rebuildmu.duckdns.org` desde el celular con datos.

## 4. Nombre que anuncia el server de juego

Panel de admin (http://localhost:8081) > configuración del sistema > IP Resolver: dejar `Custom` y cambiar el
parámetro a `rebuildmu.duckdns.org`. Guardar y `docker compose ... restart openmu-startup`.
Con los dos nombres actualizados da la misma IP, así que no corta a nadie.

## 5. Launcher de los amigos

En `launcher.config` de cada uno: `<Address>rebuildmu.duckdns.org</Address>`.

## 6. Cookie del portal

Con la imagen nueva (PR del rebranding) la cookie pasa a `rebuildmu_session` y la clave a `RebuildMuPortal`:
todos quedan deslogueados de la web una vez y vuelven a entrar con su usuario y contraseña.

## Más adelante: dejar el nombre viejo

Cuando nadie use `peroniamu`: sacar `, peroniamu.duckdns.org` de `PORTAL_DOMAIN`, volver a levantar caddy y
cambiar la tarea a `domains=rebuildmu`.
