@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"

rem Build lai image AI server (quan ly nhieu mo hinh, xem README.md) va thay container art-ai.
rem Thu muc "models" canh file nay duoc gan vao /models: moi mo hinh la mot thu muc con, them mo hinh khong can build lai.
rem Container cu duoc giu lai ten art-ai-old de quay lai khi can. API_KEY va RATE_LIMIT_* lay tu container cu, khong in ra man hinh.

set "NAME=art-ai"
set "OLD=art-ai-old"
set "IMAGE=art-ai-registry:v1.1.4-r1"
set "HOSTPORT=8101"
set "MODELS=%~dp0models"
set "ENVFILE=%TEMP%\art-ai-%RANDOM%.env"

echo [1/6] Kiem tra Docker...
docker info >nul 2>&1 || (echo LOI: Docker chua chay. Hay mo Docker Desktop roi chay lai. & goto :fail)

echo [2/6] Lay API_KEY va RATE_LIMIT_* tu container "%NAME%"...
docker inspect %NAME% >nul 2>&1 || (echo LOI: khong thay container "%NAME%". Neu da doi ten truoc do thi sua bien NAME o dau file. & goto :fail)
docker inspect %NAME% --format "{{range .Config.Env}}{{println .}}{{end}}" | findstr /B /C:"API_KEY=" /C:"RATE_LIMIT_" /C:"MODEL_NAME=" > "%ENVFILE%"
findstr /B /C:"API_KEY=" "%ENVFILE%" >nul || (echo LOI: container cu khong co API_KEY. & goto :fail)

if not exist "%MODELS%" mkdir "%MODELS%"

echo [3/6] Build image %IMAGE% (lop mong tren dungnq57/logbert-fastapi-full:v1.1.4)...
docker build -t %IMAGE% . || (echo LOI: build that bai. & goto :fail)

echo [4/6] Dung container cu va doi ten thanh %OLD% (khong xoa)...
docker rm -f %OLD% >nul 2>&1
docker stop %NAME% >nul 2>&1
docker rename %NAME% %OLD% || (echo LOI: khong doi ten duoc container cu. & goto :fail)

echo [5/6] Chay container moi, cong %HOSTPORT% -^> 8000...
docker run -d --name %NAME% -p %HOSTPORT%:8000 --env-file "%ENVFILE%" -e MODELS_DIR=/models -v "%MODELS%:/models:ro" --restart unless-stopped %IMAGE% >nul
if errorlevel 1 goto :rollback

echo [6/6] Cho AI server nap mo hinh (toi da 120 giay)...
set /a TRY=0
:wait
set /a TRY+=1
curl -s -m 5 http://127.0.0.1:%HOSTPORT%/health | findstr /C:"\"model_loaded\":true" >nul
if not errorlevel 1 goto :ok
if %TRY% GEQ 60 goto :rollback
ping -n 3 127.0.0.1 >nul
goto :wait

:ok
echo.
echo Da chay xong. /health tra ve:
curl -s http://127.0.0.1:%HOSTPORT%/health
echo.
echo.
echo Container cu van con ten %OLD% (da dung). Khi on dinh thi xoa: docker rm %OLD%
del "%ENVFILE%" >nul 2>&1
exit /b 0

:rollback
echo.
echo LOI: container moi khong len duoc. 40 dong log cuoi:
docker logs --tail 40 %NAME%
echo.
echo Dang quay lai container cu...
docker rm -f %NAME% >nul 2>&1
docker rename %OLD% %NAME% >nul 2>&1
docker start %NAME% >nul 2>&1
echo Da khoi dong lai container cu (%NAME%).

:fail
del "%ENVFILE%" >nul 2>&1
exit /b 1
