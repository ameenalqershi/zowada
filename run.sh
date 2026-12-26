#!/usr/bin/env bash
cd "$(dirname "$0")/backend/src/Zowada.Api" && exec dotnet run -c Release
