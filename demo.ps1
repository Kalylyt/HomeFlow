# Demonstracao da apresentacao: roda os 3 testes exigidos, um de cada vez.
# Uso: .\demo.ps1

dotnet build -nologo -v q | Out-Null

Write-Host "`n=== 1. Arquivo valido com aninhamento (mostrando a pilha) ===" -ForegroundColor Cyan
dotnet run --no-build -- testes/v4_aninh.txt --trace

Write-Host "`n=== 2. Erro de argumento (AJUSTAR sem valor) ===" -ForegroundColor Cyan
dotnet run --no-build -- testes/i3_falta.txt

Write-Host "`n=== 3. Erro de bloco (REPETIR sem FIM) ===" -ForegroundColor Cyan
dotnet run --no-build -- testes/i8_abertsem.txt
