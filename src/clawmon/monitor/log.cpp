/*
clawmon - print to file with automatic filename assignment
Copyright (C) 2023 // Andrew Hess // clawSoft
Modifications Copyright (C) 2026 F.Figueiredo (ProEdgeMaster)

MFILEMON - print to file with automatic filename assignment
Copyright (C) 2007-2015 Monti Lorenzo

This program is free software; you can redistribute it and/or
modify it under the terms of the GNU General Public License
as published by the Free Software Foundation; either version 2
of the License, or (at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program; if not, write to the Free Software
Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301, USA.
*/

#include "stdafx.h"
#include "log.h"
#include "port.h"
#include <string.h>
#include <stdarg.h>

static const unsigned short int BOM = 0xFEFF;

CMfmLog* g_pLog = NULL;

CMfmLog::CMfmLog()
	: m_nLogLevel(LOGLEVEL_NONE)
	, m_hWakeEvent(NULL)
	, m_hLogThread(NULL)
	, m_bShutdown(false)
{
	m_hLogFile = CreateFileW(L"clawmon.log", GENERIC_READ | GENERIC_WRITE,
		FILE_SHARE_READ, NULL, CREATE_ALWAYS, 0, NULL);

	if (m_hLogFile != INVALID_HANDLE_VALUE)
	{
		DWORD wri;
		WriteFile(m_hLogFile, &BOM, sizeof(BOM), &wri, NULL);
	}

	InitializeCriticalSection(&m_CSLog);
	m_hWakeEvent = CreateEventW(NULL, FALSE, FALSE, NULL);
	if (m_hWakeEvent)
		m_hLogThread = CreateThread(NULL, 0, WriterThreadProc, this, 0, NULL);
}

CMfmLog::~CMfmLog()
{
	if (m_hLogThread)
	{
		EnterCriticalSection(&m_CSLog);
		m_bShutdown = true;
		LeaveCriticalSection(&m_CSLog);
		if (m_hWakeEvent)
			SetEvent(m_hWakeEvent);
		WaitForSingleObject(m_hLogThread, 5000);
		CloseHandle(m_hLogThread);
		m_hLogThread = NULL;
	}
	if (m_hWakeEvent)
	{
		CloseHandle(m_hWakeEvent);
		m_hWakeEvent = NULL;
	}
	if (m_hLogFile != INVALID_HANDLE_VALUE)
	{
		CloseHandle(m_hLogFile);
		m_hLogFile = INVALID_HANDLE_VALUE;
	}
	DeleteCriticalSection(&m_CSLog);
}

DWORD WINAPI CMfmLog::WriterThreadProc(LPVOID lpParam)
{
	static_cast<CMfmLog*>(lpParam)->WriterLoop();
	return 0;
}

void CMfmLog::WriterLoop()
{
	for (;;)
	{
		WaitForSingleObject(m_hWakeEvent, INFINITE);

		std::queue<std::wstring> batch;
		EnterCriticalSection(&m_CSLog);
		batch.swap(m_logQueue);
		bool shutdown = m_bShutdown;
		LeaveCriticalSection(&m_CSLog);

		if (m_hLogFile != INVALID_HANDLE_VALUE && !batch.empty())
		{
			while (!batch.empty())
			{
				const std::wstring& line = batch.front();
				DWORD wri = 0;
				WriteFile(m_hLogFile, line.c_str(), static_cast<DWORD>(line.size() * sizeof(WCHAR)), &wri, NULL);
				batch.pop();
			}
			FlushFileBuffers(m_hLogFile);
		}

		if (shutdown)
			break;
	}
}

void CMfmLog::SetLogLevel(DWORD nLevel)
{
	if (nLevel < LOGLEVEL_MIN)
		nLevel = LOGLEVEL_MIN;
	else if (nLevel > LOGLEVEL_MAX)
		nLevel = LOGLEVEL_MAX;

	m_nLogLevel = nLevel;
}

void CMfmLog::Log(DWORD nLevel, CPort* pPort, LPCWSTR szFormat, ...)
{
	if (m_hLogFile != INVALID_HANDLE_VALUE &&
		m_nLogLevel >= nLevel)
	{
		WCHAR szBuf1[MAXLOGLINE];
		WCHAR szBuf2[MAXLOGLINE];
		va_list args;

		va_start(args, szFormat);

		vswprintf_s(szBuf1, LENGTHOF(szBuf1), szFormat, args);

		va_end(args);

		swprintf_s(szBuf2, LENGTHOF(szBuf2), L"%s: %s", pPort->PortName(), szBuf1);

		Log(nLevel, szBuf2);
	}
}

void CMfmLog::Log(DWORD nLevel, LPCWSTR szFormat, ...)
{
	if (m_hLogFile != INVALID_HANDLE_VALUE &&
		m_nLogLevel >= nLevel)
	{
		SYSTEMTIME st;
		WCHAR szBuf[MAXLOGLINE - 25];
		va_list args;

		va_start(args, szFormat);

		vswprintf_s(szBuf, LENGTHOF(szBuf), szFormat, args);

		va_end(args);

		GetLocalTime(&st);

		WCHAR szLine[MAXLOGLINE];
		int len = swprintf_s(szLine, LENGTHOF(szLine), L"%02i/%02i/%04i %02i:%02i:%02i.%03i %s\r\n",
			st.wMonth, st.wDay, st.wYear, st.wHour, st.wMinute, st.wSecond, st.wMilliseconds, szBuf);

		if (len > 0)
		{
			if (m_hLogThread)
			{
				EnterCriticalSection(&m_CSLog);
				m_logQueue.emplace(szLine, static_cast<size_t>(len));
				LeaveCriticalSection(&m_CSLog);
				SetEvent(m_hWakeEvent);
			}
			else
			{
				DWORD wri = 0;
				EnterCriticalSection(&m_CSLog);
				WriteFile(m_hLogFile, szLine, static_cast<DWORD>(len * sizeof(WCHAR)), &wri, NULL);
				FlushFileBuffers(m_hLogFile);
				LeaveCriticalSection(&m_CSLog);
			}
		}
	}
}