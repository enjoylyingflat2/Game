@echo off
chcp 65001 >nul
title 看板（不要關）
start "" http://127.0.0.1:8777
C:\ProgramData\miniconda3\python.exe -X utf8 D:\Game\tools\team\board.py
