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
#include "port.h"
#include "log.h"
#include <string>
#include <vector>
#include <Shlobj.h>
#include <sddl.h>
#include <Knownfolders.h>
#include <limits.h>
#include "..\common\autoclean.h"
#include "..\common\defs.h"
#include "..\common\monutils.h"

//-------------------------------------------------------------------------------------
static BOOL EnablePrivilege(
	HANDLE hToken,                      // access token handle
	LPCWSTR lpszPrivilege,              // name of privilege to enable/disable
	BOOL bEnablePrivilege,              // to enable or disable privilege
	PTOKEN_PRIVILEGES PreviousState		// previous state
)
{
	TOKEN_PRIVILEGES tp;
	LUID luid;

	if (!LookupPrivilegeValueW(NULL, lpszPrivilege, &luid))
	{
		return FALSE;
	}

	tp.PrivilegeCount = 1;
	tp.Privileges[0].Luid = luid;
	if (bEnablePrivilege)
		tp.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
	else
		tp.Privileges[0].Attributes = 0;

	DWORD Size = sizeof(TOKEN_PRIVILEGES);
	// Enable the privilege or disable all privileges.
	if (!AdjustTokenPrivileges(hToken, FALSE, &tp, sizeof(TOKEN_PRIVILEGES),
		PreviousState, &Size))
	{
		return FALSE;
	}

	if (GetLastError() == ERROR_NOT_ALL_ASSIGNED)
	{
		return FALSE;
	}

	return TRUE;
}

//-------------------------------------------------------------------------------------
// Extracts the executable path from a command line for explicit CreateProcessW lpApplicationName.
static std::wstring ExtractExecutablePath(LPCWSTR cmdLine)
{
	if (!cmdLine)
		return std::wstring();

	while (*cmdLine == L' ' || *cmdLine == L'\t')
		++cmdLine;

	if (*cmdLine == L'"')
	{
		++cmdLine;
		LPCWSTR endQuote = wcschr(cmdLine, L'"');
		if (endQuote)
			return std::wstring(cmdLine, endQuote - cmdLine);
		return std::wstring(cmdLine);
	}

	if (GetFileAttributesW(cmdLine) != INVALID_FILE_ATTRIBUTES)
		return std::wstring(cmdLine);

	LPCWSTR end = cmdLine;
	while (*end && *end != L' ' && *end != L'\t')
		++end;
	std::wstring firstToken(cmdLine, end - cmdLine);
	if (!firstToken.empty() && GetFileAttributesW(firstToken.c_str()) != INVALID_FILE_ATTRIBUTES)
		return firstToken;

	return std::wstring();
}

//-------------------------------------------------------------------------------------
// SID of the user of a token as text (S-1-5-21-...), empty if it cannot be read.
static std::wstring TokenUserSidString(HANDLE hToken)
{
	std::wstring result;
	if (!hToken)
		return result;

	DWORD cb = 0;
	GetTokenInformation(hToken, TokenUser, NULL, 0, &cb);
	if (cb == 0)
		return result;

	std::vector<BYTE> buffer(cb);
	if (!GetTokenInformation(hToken, TokenUser, buffer.data(), cb, &cb))
		return result;

	LPWSTR szSid = NULL;
	if (ConvertSidToStringSidW(((TOKEN_USER*)buffer.data())->User.Sid, &szSid))
	{
		result = szSid;
		LocalFree(szSid);
	}
	return result;
}

//-------------------------------------------------------------------------------------
static bool ReadPipeLine(HANDLE hPipe, std::string& outLine)
{
	outLine.clear();
	char ch = 0;
	DWORD bytesRead = 0;
	while (outLine.size() < 4096)
	{
		if (!ReadFile(hPipe, &ch, 1, &bytesRead, NULL) || bytesRead == 0)
			return !outLine.empty();
		if (ch == '\n')
			break;
		if (ch != '\r')
			outLine.push_back(ch);
	}
	return true;
}

//-------------------------------------------------------------------------------------
// Fast path: if ButeoPDF.exe is already running in the user's session, send the job
// directly over its Named Pipe instead of spawning ButeoPDF.Bridge.exe + ButeoPDF.exe.
static bool TryNotifyRunningInstanceViaPipe(HANDLE utoken, LPCWSTR infFilePath)
{
	if (!infFilePath || !*infFilePath)
		return false;

	DWORD sessionId = 0xFFFFFFFF;
	DWORD retLen = 0;
	if (utoken && GetTokenInformation(utoken, TokenSessionId, &sessionId, sizeof(sessionId), &retLen))
	{
		// Resolved user session ID from token
	}
	else
	{
		sessionId = WTSGetActiveConsoleSessionId();
	}

	if (sessionId == 0xFFFFFFFF)
		return false;

	std::wstring pipePath = L"\\\\.\\pipe\\ButeoPDF-" + std::to_wstring(sessionId);
	if (!WaitNamedPipeW(pipePath.c_str(), 150))
		return false;

	HANDLE hPipe = CreateFileW(pipePath.c_str(), GENERIC_READ | GENERIC_WRITE, 0, NULL, OPEN_EXISTING, 0, NULL);
	if (hPipe == INVALID_HANDLE_VALUE)
		return false;

	bool notified = false;
	std::string greeting;
	if (ReadPipeLine(hPipe, greeting) && _strnicmp(greeting.c_str(), "HELLO", 5) == 0)
	{
		std::wstring msgW = std::wstring(L"NewJob|") + infFilePath + L"\r\n";
		int utf8Len = WideCharToMultiByte(CP_UTF8, 0, msgW.c_str(), static_cast<int>(msgW.size()), NULL, 0, NULL, NULL);
		if (utf8Len > 0)
		{
			std::string msgUtf8(utf8Len, '\0');
			WideCharToMultiByte(CP_UTF8, 0, msgW.c_str(), static_cast<int>(msgW.size()), &msgUtf8[0], utf8Len, NULL, NULL);
			DWORD bytesWritten = 0;
			if (WriteFile(hPipe, msgUtf8.data(), static_cast<DWORD>(msgUtf8.size()), &bytesWritten, NULL))
			{
				FlushFileBuffers(hPipe);
				std::string answer;
				if (ReadPipeLine(hPipe, answer) && _stricmp(answer.c_str(), "OK") == 0)
					notified = true;
			}
		}
	}

	CloseHandle(hPipe);
	return notified;
}

//-------------------------------------------------------------------------------------
static BOOL GetPrimaryToken(LPWSTR lpszUsername, LPWSTR lpszDomain, LPWSTR lpszPassword,
	PHANDLE phToken, BOOL* bRestrictedToken)
{
	DWORD dwLength;
	*bRestrictedToken = FALSE;

	return LogonUserW(lpszUsername, lpszDomain, lpszPassword, LOGON32_LOGON_INTERACTIVE,
		LOGON32_PROVIDER_DEFAULT, phToken);
}

//-------------------------------------------------------------------------------------
CPort::CPort()
{
	Initialize();
}

//-------------------------------------------------------------------------------------
CPort::CPort(LPCWSTR szPortName)
{
	Initialize(szPortName);
}

//-------------------------------------------------------------------------------------
CPort::CPort(LPPORTCONFIG pPortConfig)
{
	Initialize(pPortConfig);
}

//-------------------------------------------------------------------------------------
void CPort::Initialize()
{
	*m_szPortName = L'\0';
	*m_szOutputPath = L'\0';
	m_szPrinterName = NULL;
	m_cchPrinterName = 0;
	m_pPattern = NULL;
	m_bOverwrite = FALSE;
	m_pUserCommand = NULL;
	*m_szExecPath = L'\0';
	m_bWaitTermination = FALSE;
	m_dwWaitTimeout = 0;
	m_bPipeData = FALSE;
	m_bHideProcess = FALSE;
	m_bRunAsPUser = TRUE;
	*m_szFileName = L'\0';
	m_hFile = INVALID_HANDLE_VALUE;
	m_hWriteThread = NULL;
	m_hWorkEvt = NULL;
	m_hDoneEvt = NULL;
	m_nJobId = 0;
	m_pJobInfo1 = NULL;
	m_pJobInfo2 = NULL;
	m_cbJobInfo1 = 0;
	m_cbJobInfo2 = 0;
	m_bPipeActive = FALSE;
	InitializeCriticalSection(&m_threadData.csBuffer);
	*m_szUser = L'\0';
	wcscpy_s(m_szDomain, LENGTHOF(m_szDomain), L".");
	*m_szPassword = L'\0';
	m_hToken = NULL;
	m_bRestrictedToken = FALSE;
	m_bLogonInvalidated = TRUE;
}

//-------------------------------------------------------------------------------------
void CPort::Initialize(LPCWSTR szPortName)
{
	Initialize();
	wcscpy_s(m_szPortName, LENGTHOF(m_szPortName), szPortName);
}

//-------------------------------------------------------------------------------------
void CPort::Initialize(LPPORTCONFIG pConfig)
{
	Initialize(pConfig->szPortName);
	wcscpy_s(m_szOutputPath, LENGTHOF(m_szOutputPath), pConfig->szOutputPath);
	SetFilePatternString(pConfig->szFilePattern);
	m_bOverwrite = pConfig->bOverwrite;
	SetUserCommandString(pConfig->szUserCommandPattern);
	wcscpy_s(m_szExecPath, LENGTHOF(m_szExecPath), pConfig->szExecPath);
	m_bWaitTermination = pConfig->bWaitTermination;
	m_dwWaitTimeout = pConfig->dwWaitTimeout;
	if (m_dwWaitTimeout > 4294967)
		m_dwWaitTimeout = 4294967;
	m_bPipeData = pConfig->bPipeData;
	m_bHideProcess = pConfig->bHideProcess;
	m_bRunAsPUser = pConfig->bRunAsPUser;
	wcscpy_s(m_szUser, LENGTHOF(m_szUser), pConfig->szUser);
	Trim(m_szUser);
	wcscpy_s(m_szDomain, LENGTHOF(m_szDomain), pConfig->szDomain);
	Trim(m_szDomain);
	if (!*m_szDomain)
		wcscpy_s(m_szDomain, LENGTHOF(m_szDomain), L".");
	wcscpy_s(m_szPassword, LENGTHOF(m_szPassword), pConfig->szPassword);

	g_pLog->Log(LOGLEVEL_ALL, L"Initializing port %s", m_szPortName);
	g_pLog->Log(LOGLEVEL_ALL, L" Output path:      %s", m_szOutputPath);
	g_pLog->Log(LOGLEVEL_ALL, L" File pattern:     %s", pConfig->szFilePattern);
	g_pLog->Log(LOGLEVEL_ALL, L" Overwrite:        %s", (m_bOverwrite ? szTrue : szFalse));
	g_pLog->Log(LOGLEVEL_ALL, L" User command:     %s", pConfig->szUserCommandPattern);
	g_pLog->Log(LOGLEVEL_ALL, L" Execute from:     %s", m_szExecPath);
	g_pLog->Log(LOGLEVEL_ALL, L" Wait termination: %s", (m_bWaitTermination ? szTrue : szFalse));
	g_pLog->Log(LOGLEVEL_ALL, L" Wait timeout:     %u", m_dwWaitTimeout);
	g_pLog->Log(LOGLEVEL_ALL, L" Use pipe:         %s", (m_bPipeData ? szTrue : szFalse));
	g_pLog->Log(LOGLEVEL_ALL, L" Run as:           %s\\%s", m_szDomain, m_szUser);
}

//-------------------------------------------------------------------------------------
CPort::~CPort()
{
	if (m_pPattern)
		delete m_pPattern;

	if (m_pUserCommand)
		delete m_pUserCommand;

	if (m_szPrinterName)
		delete[] m_szPrinterName;

	if (m_pJobInfo1)
		delete[] m_pJobInfo1;

	if (m_pJobInfo2)
		delete[] m_pJobInfo2;

	if (m_hWriteThread)
	{
		EnterCriticalSection(&m_threadData.csBuffer);
		m_threadData.lpBuffer = NULL;
		LeaveCriticalSection(&m_threadData.csBuffer);
		SetEvent(m_hWorkEvt);
		WaitForSingleObject(m_hDoneEvt, INFINITE);
		CloseHandle(m_hWriteThread);
		m_hWriteThread = NULL;
	}

	if (m_hWorkEvt)
		CloseHandle(m_hWorkEvt);

	if (m_hDoneEvt)
		CloseHandle(m_hDoneEvt);

	DeleteCriticalSection(&m_threadData.csBuffer);
}

//-------------------------------------------------------------------------------------
void CPort::SetFilePatternString(LPCWSTR szPattern)
{
	if (m_pPattern)
		delete m_pPattern;

	m_pPattern = new CPattern(szPattern, this, FALSE);
}

//-------------------------------------------------------------------------------------
void CPort::SetUserCommandString(LPCWSTR szPattern)
{
	if (m_pUserCommand)
		delete m_pUserCommand;

	m_pUserCommand = new CPattern(szPattern, this, TRUE);
}

//-------------------------------------------------------------------------------------
LPCWSTR CPort::FilePattern() const
{
	if (m_pPattern)
		return m_pPattern->PatternString();
	else
		return CPattern::szDefaultFilePattern;
}

//-------------------------------------------------------------------------------------
LPCWSTR CPort::UserCommandPattern() const
{
	if (m_pUserCommand)
		return m_pUserCommand->PatternString();
	else
		return CPattern::szDefaultUserCommand;
}

//-------------------------------------------------------------------------------------
BOOL CPort::StartJob(DWORD nJobId, LPWSTR szJobTitle, LPWSTR szPrinterName)
{
	UNREFERENCED_PARAMETER(szJobTitle);

	if (!m_pPattern)
		return FALSE;

	m_nJobId = nJobId;

	m_pPattern->Reset();

	//retrieve job info
	DWORD cbNeeded;

	CPrinterHandle printer(szPrinterName);

	if (!printer.Handle())
	{
		g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::StartJob: OpenPrinterW failed (%i)", GetLastError());
		return FALSE;
	}

	//JOB_INFO_1
	GetJobW(printer, nJobId, 1, NULL, 0, &cbNeeded);

	if (!m_pJobInfo1 || m_cbJobInfo1 < cbNeeded)
	{
		if (m_pJobInfo1)
			delete[] m_pJobInfo1;

		m_cbJobInfo1 = cbNeeded;
		m_pJobInfo1 = (JOB_INFO_1W*)new BYTE[cbNeeded];
	}

	if (!GetJobW(printer, nJobId, 1, (LPBYTE)m_pJobInfo1, m_cbJobInfo1, &cbNeeded))
	{
		g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::StartJob: GetJobW failed (%i)", GetLastError());
		return FALSE;
	}

	//JOB_INFO_2
	GetJobW(printer, nJobId, 2, NULL, 0, &cbNeeded);

	if (!m_pJobInfo2 || m_cbJobInfo2 < cbNeeded)
	{
		if (m_pJobInfo2)
			delete[] m_pJobInfo2;

		m_cbJobInfo2 = cbNeeded;
		m_pJobInfo2 = (JOB_INFO_2W*)new BYTE[cbNeeded];
	}

	if (!GetJobW(printer, nJobId, 2, (LPBYTE)m_pJobInfo2, m_cbJobInfo2, &cbNeeded))
	{
		g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::StartJob: GetJobW failed (%i)", GetLastError());
		return FALSE;
	}

	//determine if a job was submitted locally by comparing local netbios name
	//with that stored into m_pJobInfo
	WCHAR szComputerName[256];
	DWORD nSize = LENGTHOF(szComputerName);

	GetComputerNameW(szComputerName, &nSize);

	m_bJobIsLocal = (
		m_pJobInfo1 &&
		(
			//the machine names are exactly the same...
			_wcsicmp(szComputerName, m_pJobInfo1->pMachineName) == 0 ||
			(
				//...or we have two extra \\ in the machine name provided by the spooler
				*m_pJobInfo1->pMachineName &&
				m_pJobInfo1->pMachineName[0] == L'\\' &&
				m_pJobInfo1->pMachineName[1] == L'\\' &&
				_wcsicmp(szComputerName, m_pJobInfo1->pMachineName + 2) == 0
				)
			)
		);

	//copy printer name locally
	size_t len = wcslen(szPrinterName) + 1;

	if (!m_szPrinterName || m_cchPrinterName < len)
	{
		if (m_szPrinterName)
			delete[] m_szPrinterName;

		m_cchPrinterName = (DWORD)len;
		m_szPrinterName = new WCHAR[len];
	}

	wcscpy_s(m_szPrinterName, m_cchPrinterName, szPrinterName);

	//event to signal work to be done
	if (!m_hWorkEvt)
		if ((m_hWorkEvt = CreateEventW(NULL, FALSE, FALSE, NULL)) == NULL)
		{
			g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::StartJob: CreateEventW failed (%i)", GetLastError());
			return FALSE;
		}

	//event to signal work has been done
	if (!m_hDoneEvt)
		if ((m_hDoneEvt = CreateEventW(NULL, FALSE, FALSE, NULL)) == NULL)
		{
			g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::StartJob: CreateEventW failed (%i)", GetLastError());
			return FALSE;
		}

	//the writing thread - since we can't create an "overlapped pipe"
	//we use threads to mimick overlapped I/O, to avoid "waiting forever"
	//on a write to a broken pipe
	if (!m_hWriteThread)
	{
		DWORD dwId = 0;
		m_threadData.pPort = this;
		if ((m_hWriteThread = CreateThread(NULL, 0, WriteThreadProc, (LPVOID)&m_threadData, 0, &dwId)) == NULL)
			return FALSE;
		g_pLog->Log(LOGLEVEL_ALL, L"Worker thread started (id: 0x%0.8X)", dwId);
	}

	return TRUE;
}

//-------------------------------------------------------------------------------------
// Spool folder of the jobs from the network (see BuildFallbackSpoolDir): jobs that were not finished hold the content of
// the printed documents, so whatever is older than a day is removed. Links are never followed.
static const ULONGLONG SPOOL_MAX_AGE_100NS = 24ULL * 60 * 60 * 10000000ULL;

static int PurgeOldSpoolFolder(const std::wstring& folder, ULONGLONG nowFt, bool isRoot, int depth)
{
	int removed = 0;
	if (depth > 4)
		return 0;

	WIN32_FIND_DATAW fd;
	HANDLE hFind = FindFirstFileW((folder + L"\\*").c_str(), &fd);
	if (hFind == INVALID_HANDLE_VALUE)
		return 0;

	do
	{
		if (wcscmp(fd.cFileName, L".") == 0 || wcscmp(fd.cFileName, L"..") == 0)
			continue;
		if (fd.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT)
			continue;

		std::wstring path = folder + L"\\" + fd.cFileName;
		if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)
		{
			removed += PurgeOldSpoolFolder(path, nowFt, false, depth + 1);
			continue;
		}

		ULARGE_INTEGER written;
		written.LowPart = fd.ftLastWriteTime.dwLowDateTime;
		written.HighPart = fd.ftLastWriteTime.dwHighDateTime;
		if (nowFt > written.QuadPart && nowFt - written.QuadPart > SPOOL_MAX_AGE_100NS)
		{
			SetFileAttributesW(path.c_str(), FILE_ATTRIBUTE_NORMAL);
			if (DeleteFileW(path.c_str()))
				removed++;
		}
	} while (FindNextFileW(hFind, &fd));
	FindClose(hFind);

	if (!isRoot)
		RemoveDirectoryW(folder.c_str()); // only works if it is empty

	return removed;
}

// Called when a job starts, at most once an hour. The result goes to the log and to the Windows Event Log (id 1200).
static void PurgeOldSpool()
{
	static ULONGLONG s_lastRun = 0;
	ULONGLONG tick = GetTickCount64();
	if (s_lastRun != 0 && tick - s_lastRun < 60ULL * 60 * 1000)
		return;
	s_lastRun = tick;

	PWSTR pszProgramData = NULL;
	if (FAILED(SHGetKnownFolderPath(FOLDERID_ProgramData, 0, NULL, &pszProgramData)) || !pszProgramData)
		return;
	std::wstring spool = std::wstring(pszProgramData) + L"\\ButeoPDF\\Spool";
	CoTaskMemFree(pszProgramData);

	DWORD attrs = GetFileAttributesW(spool.c_str());
	if (attrs == INVALID_FILE_ATTRIBUTES || !(attrs & FILE_ATTRIBUTE_DIRECTORY) || (attrs & FILE_ATTRIBUTE_REPARSE_POINT))
		return;

	FILETIME now;
	GetSystemTimeAsFileTime(&now);
	ULARGE_INTEGER nowUi;
	nowUi.LowPart = now.dwLowDateTime;
	nowUi.HighPart = now.dwHighDateTime;

	int removed = PurgeOldSpoolFolder(spool, nowUi.QuadPart, true, 0);
	if (removed <= 0)
		return;

	g_pLog->Log(LOGLEVEL_WARNINGS, L"Removed %d file(s) older than one day from the spool folder %s", removed, spool.c_str());

	HANDLE hSource = RegisterEventSourceW(NULL, L"ButeoPDF");
	if (hSource)
	{
		WCHAR message[512];
		swprintf_s(message, L"{\"event.action\":\"spool-cleanup\",\"event.outcome\":\"success\",\"files.removed\":%d,\"retention.hours\":24,\"source\":\"print monitor\"}", removed);
		LPCWSTR strings[1] = { message };
		ReportEventW(hSource, EVENTLOG_INFORMATION_TYPE, 0, 1200, NULL, 1, 0, strings, NULL);
		DeregisterEventSource(hSource);
	}
}

//-------------------------------------------------------------------------------------
DWORD CPort::CreateOutputFile()
{
	if (!m_pPattern)
		return ERROR_CAN_NOT_COMPLETE;

	PurgeOldSpool();

	/*start composing the output filename*/
	wcscpy_s(m_szFileName, LENGTHOF(m_szFileName), m_szOutputPath);

	/*append a backslash*/
	size_t pos = wcslen(m_szFileName);
	if (pos == 0 || m_szFileName[pos - 1] != L'\\')
	{
		wcscat_s(m_szFileName, LENGTHOF(m_szFileName), L"\\");
		pos++;
	}

	/*the search algorithm uses search strings from "search fields", if any*/
	WCHAR szSearchPath[MAX_PATH + 1];
	wcscpy_s(szSearchPath, LENGTHOF(szSearchPath), m_szFileName);

	// The spooler runs as SYSTEM and the output folder of a local job is inside the profile of the user. Creating
	// folders and files there as SYSTEM would let the user redirect them with a junction or a symbolic link, so
	// everything is done as the user who printed. If that user cannot be identified the job is refused.
	HANDLE hOwnToken = get_token_for_user((LPCTSTR)UserName());
	HANDLE hImp = m_hToken;
	if (!hImp && IsLocalJob())
	{
		hImp = hOwnToken;
		if (!hImp)
		{
			g_pLog->Log(LOGLEVEL_ERRORS, L"CPort::CreateOutputFile: no token for the user of a local job, refusing to work as SYSTEM");
			return ERROR_ACCESS_DENIED;
		}
	}

	if (hImp)
	{
		if (!ImpersonateLoggedOnUser(hImp))
		{
			DWORD dwErr = GetLastError();
			g_pLog->Log(LOGLEVEL_ERRORS, L"CPort::CreateOutputFile: ImpersonateLoggedOnUser failed (%i)", dwErr);
			if (hOwnToken)
				CloseHandle(hOwnToken);
			return dwErr;
		}
	}

	DWORD dwRet = ERROR_SUCCESS;
	DWORD dwCreationDisposition;

	if (m_bOverwrite)
		dwCreationDisposition = CREATE_ALWAYS; // request that a new file be created
	else
		dwCreationDisposition = CREATE_NEW; // request that we're also the creators of the file

	/*start finding a file name*/
	do
	{
		m_szFileName[pos] = L'\0';
		szSearchPath[pos] = L'\0';

		/*get current value from pattern*/
		LPWSTR szFileName = m_pPattern->Value();
		LPWSTR szSearchName = m_pPattern->SearchValue();

		/*append it to output file name*/
		wcscat_s(m_szFileName, LENGTHOF(m_szFileName), szFileName);
		wcscat_s(szSearchPath, LENGTHOF(szSearchPath), szSearchName);

		SetHomeDirectory(hOwnToken);
		if (!*m_szOutputPath)
		{
			dwRet = ERROR_PATH_NOT_FOUND;
			goto cleanup;
		}

		/*check if parent directory exists*/
		//GetFileParent(m_szFileName, m_szParent, LENGTHOF(m_szParent));

		//if ((dwRet = RecursiveCreateFolder(m_szParent)) != ERROR_SUCCESS)
		//{
		//	g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: can't create output directory (%i)", dwRet);
		//	dwRet = ERROR_DIRECTORY;
		//	goto cleanup;
		//}

		//is this file name usable?
		if (!m_bOverwrite && FilePatternExists(szSearchPath))
			continue;

		RecursiveCreateFolder(m_szOutputPath); // still impersonating the user
		GenerateGuid();
		SetFileName();
		SetInfPath();
		SetPsPath();

		//ok we got a valid filename, create it
		if (m_bPipeData)
		{
			if (!m_pUserCommand || !*m_pUserCommand->PatternString())
			{
				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: empty user command, can't continue");
				dwRet = ERROR_CAN_NOT_COMPLETE;
				goto cleanup;
			}

			HANDLE hStdinR, hStdoutW, hStdoutR;
			SECURITY_ATTRIBUTES saAttr;

			saAttr.nLength = sizeof(saAttr);
			saAttr.bInheritHandle = TRUE;
			saAttr.lpSecurityDescriptor = NULL;

			//we have an external program to send data to
			//2009-06-12 batch files are executed through cmd.exe
			//with /C switch. cmd.exe won't start if we do not supply
			//a stdout handle
			if (!CreatePipe(&hStdinR, &m_hFile, &saAttr, 0) ||
				!CreatePipe(&hStdoutR, &hStdoutW, &saAttr, 0) ||
				!SetHandleInformation(m_hFile, HANDLE_FLAG_INHERIT, 0) ||
				!SetHandleInformation(hStdoutR, HANDLE_FLAG_INHERIT, 0))
			{
				g_pLog->Log(LOGLEVEL_ERRORS, this,
					L"CPort::CreateOutputFile: can't create pipes (%i)", GetLastError());
				dwRet = ERROR_FILE_INVALID;
				goto cleanup;
			}

			STARTUPINFOW si;
			ZeroMemory(&si, sizeof(si));
			si.cb = sizeof(si);
			si.hStdInput = hStdinR;
			si.hStdOutput = hStdoutW;
			si.hStdError = hStdoutW;
			if (m_bHideProcess)
				si.wShowWindow = SW_HIDE;
			else
			{
				si.wShowWindow = SW_SHOWNORMAL;
				const wchar_t* constStr = L"";
				LPWSTR variable = const_cast<LPWSTR>(constStr);
				si.lpDesktop = variable;
			}
			si.dwFlags |= STARTF_USESTDHANDLES | STARTF_USESHOWWINDOW;

			//			if (!BuildCommandLine())
			//				return ERROR_CAN_NOT_COMPLETE;

			//create child process - give up in case of failure since we need to write to process
			std::wstring cmdLine(m_pUserCommand->Value() ? m_pUserCommand->Value() : L"");
			std::wstring appPath = ExtractExecutablePath(cmdLine.c_str());
			BOOL bRes = CreateProcessW(
				appPath.empty() ? NULL : appPath.c_str(),
				cmdLine.empty() ? NULL : &cmdLine[0],
				NULL, NULL, TRUE, 0, NULL,
				(*m_szExecPath) ? m_szExecPath : NULL, &si, &m_procInfo);

			DWORD dwErr = GetLastError();

			//close stdout and stdin pipe after child process has inherited them
			CloseHandle(hStdoutW);
			CloseHandle(hStdinR);

			if (!bRes)
			{
				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: CreateProcessW failed (%i)", dwErr);
				g_pLog->Log(LOGLEVEL_ERRORS, L" User command = %s", m_pUserCommand->Value());
				g_pLog->Log(LOGLEVEL_ERRORS, L" Execute from = %s", m_szExecPath);

				WCHAR szBuf[128];
				DWORD dwCb = LENGTHOF(szBuf);
				GetUserNameW(szBuf, &dwCb);
				g_pLog->Log(LOGLEVEL_ERRORS, L" Running as   = %s", szBuf);

				CloseHandle(hStdoutR);

				dwRet = ERROR_CAN_NOT_COMPLETE;
				goto cleanup;
			}

			m_bPipeActive = TRUE;

			//start reading thread - the thread will read and discard anything that comes from
			//the external program, and finally close handle to our end of stdout
			HANDLE hReadThread = NULL;
			DWORD dwId = 0;
			if ((hReadThread = CreateThread(NULL, 0, ReadThreadProc, (LPVOID)hStdoutR, 0, &dwId)) == NULL)
			{
				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: CreateThread failed (%i)", GetLastError());
				dwRet = ERROR_CAN_NOT_COMPLETE;
				goto cleanup;
			}

			//we immediately close handle to the thread and leave it
			//around making its job until it's done
			CloseHandle(hReadThread);

			goto cleanup;
		}
		else
		{
			//output on a regular file
			/* moment B */
			m_hFile = CreateFileW(m_szFileName, GENERIC_WRITE, 0,
				NULL, dwCreationDisposition, FILE_ATTRIBUTE_NORMAL, NULL);

			if (m_hFile == INVALID_HANDLE_VALUE)
			{
				//did somebody already create the file between moment A and moment B?
				if (!m_bOverwrite && GetLastError() == ERROR_FILE_EXISTS)
					continue;

				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: CreateFileW failed (%i)", GetLastError());
				dwRet = ERROR_FILE_INVALID;
			}

			goto cleanup;
		}
	} while (m_pPattern->NextValue()); //loop until there are no more combinations for pattern

	g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::CreateOutputFile: can't get a valid filename");

	dwRet = ERROR_FILE_EXISTS;

cleanup:
	if (hImp)
		RevertToSelf();
	if (hOwnToken)
		CloseHandle(hOwnToken);

	return dwRet;
}

//-------------------------------------------------------------------------------------
BOOL CPort::WriteToFile(LPCVOID lpBuffer, DWORD cbBuffer, LPDWORD pcbWritten)
{
	//if we're writing to a pipe, make sure proces is alive
	if (m_bPipeActive)
	{
		DWORD dwCode = 0;

		if (!GetExitCodeProcess(m_procInfo.hProcess, &dwCode) ||
			dwCode != STILL_ACTIVE)
		{
			m_bPipeActive = FALSE;
			SetLastError(ERROR_CAN_NOT_COMPLETE);
			return FALSE;
		}
	}

	//pass buffer to the write thread
	m_threadData.lpBuffer = lpBuffer;
	m_threadData.cbBuffer = cbBuffer;
	m_threadData.pcbWritten = pcbWritten;

	//wake up thread
	SetEvent(m_hWorkEvt);

	for (;;)
	{
		switch (WaitForSingleObject(m_hDoneEvt, 10000))
		{
		case WAIT_OBJECT_0:
			return TRUE;
			break;
		case WAIT_TIMEOUT:
			if (!m_bJobIsLocal || MessageBoxW(GetDesktopWindow(), szMsgUserCommandLocksSpooler, szAppTitle, MB_YESNO) == IDNO)
			{
				TerminateThread(m_hWriteThread, 1);
				CloseHandle(m_hWriteThread);
				m_hWriteThread = NULL;
				return FALSE;
			}
			break;
		default:
			return FALSE;
		}
	}
}

//-------------------------------------------------------------------------------------
DWORD WINAPI CPort::WriteThreadProc(LPVOID lpParam)
{
	LPTHREADDATA pData = (LPTHREADDATA)lpParam;

	for (;;)
	{
		//wait signal from main thread
		if (WaitForSingleObject(pData->pPort->m_hWorkEvt, INFINITE) == WAIT_OBJECT_0)
		{
			EnterCriticalSection(&pData->csBuffer);

			if (pData->lpBuffer == NULL)
			{
				LeaveCriticalSection(&pData->csBuffer);
				SetEvent(pData->pPort->m_hDoneEvt);
				return 0;
			}

			pData->bStatus = WriteFile(pData->pPort->m_hFile, pData->lpBuffer, pData->cbBuffer,
				pData->pcbWritten, NULL);

			LeaveCriticalSection(&pData->csBuffer);
		}

		//signal we're done
		SetEvent(pData->pPort->m_hDoneEvt);
	}
}

//-------------------------------------------------------------------------------------
DWORD WINAPI CPort::ReadThreadProc(LPVOID lpParam)
{
	HANDLE hStdoutR = (HANDLE)lpParam;

	char buf[512];
	DWORD dwRead;

	//we read and simply trash anything that comes from the user command
	for (;;)
	{
		BOOL bRes;
		bRes = ReadFile(hStdoutR, buf, sizeof(buf), &dwRead, NULL);
		if (!bRes || dwRead == 0)
			break;
	}

	//done, close handle to our end of the pipe
	CloseHandle(hStdoutR);

	return 0;
}

//-------------------------------------------------------------------------------------
BOOL CPort::EndJob()
{
	if (!m_pPattern)
		return FALSE;

	//done with the file, close it and flush buffers
	FlushFileBuffers(m_hFile);
	CloseHandle(m_hFile);
	m_hFile = INVALID_HANDLE_VALUE;
	m_bPipeActive = FALSE;

	//tell the spooler we are done with the job
	CPrinterHandle printer(m_szPrinterName);

	if (printer.Handle())
		SetJobW(printer, JobId(), 0, NULL, JOB_CONTROL_DELETE);

	//start user command
	if (!m_bPipeData && m_pUserCommand && *m_pUserCommand->PatternString())
	{
		STARTUPINFOW si;

		ZeroMemory(&m_procInfo, sizeof(m_procInfo));
		ZeroMemory(&si, sizeof(si));
		si.cb = sizeof(si);

		LPWSTR username = (LPWSTR)(LPCWSTR)UserName();
		HANDLE utoken = get_token_for_user(username);

		// the control file is in the folder of the user: write it as that user, never as SYSTEM
		bool bControlFile = true;
		if (IsLocalJob())
		{
			if (utoken && ImpersonateLoggedOnUser(utoken))
			{
				WriteControlFile();
				RevertToSelf();
			}
			else
			{
				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::EndJob: no token for the user of a local job, the control file is not written");
				bControlFile = false;
			}
		}
		else
			WriteControlFile();

		if (bControlFile && !TryNotifyRunningInstanceViaPipe(utoken, infpath))
		{
			std::wstring userCmd(m_pUserCommand->Value() ? m_pUserCommand->Value() : L"");
			std::wstring appPath = ExtractExecutablePath(userCmd.c_str());
			std::wstring fullCmd = userCmd + L" /INFODATAFILE=\"" + infpath + L"\"";

			// The program started here runs as SYSTEM and must not take the identity of the user, or the kind of job,
			// from the control file (the user can write it): they are given on the command line instead.
			const bool bLocal = IsLocalJob();
			fullCmd += bLocal ? L" /JOBLOCAL=1" : L" /JOBLOCAL=0";
			if (bLocal)
			{
				std::wstring sid = TokenUserSidString(utoken);
				if (!sid.empty())
					fullCmd += L" /JOBUSERSID=" + sid;
			}

			if (!CreateProcessW(
				appPath.empty() ? NULL : appPath.c_str(),
				&fullCmd[0],
				NULL, NULL, FALSE, 0, NULL,
				(*m_szExecPath) ? m_szExecPath : NULL, &si, &m_procInfo))
			{
				DWORD dwErr = GetLastError();
				g_pLog->Log(LOGLEVEL_ERRORS, this, L"CPort::EndDocPort: CreateProcessW failed (%i)", dwErr);
			}
		}

		if (utoken)
			CloseHandle(utoken);
	}

	//maybe wait and close handles to child process
	if (m_procInfo.hProcess)
	{
		if (m_bWaitTermination)
		{
			BOOL bDone = FALSE;

			while (!bDone)
			{
				switch (WaitForSingleObject(m_procInfo.hProcess, m_dwWaitTimeout ? m_dwWaitTimeout * 1000 : INFINITE))
				{
				case WAIT_OBJECT_0:
					bDone = TRUE;
					break;
				case WAIT_TIMEOUT:
					if (!m_bJobIsLocal || MessageBoxW(GetDesktopWindow(), szMsgUserCommandLocksSpooler, szAppTitle, MB_YESNO) == IDNO)
						bDone = TRUE;
					break;
				}
			}
		}
		CloseHandle(m_procInfo.hProcess);
		CloseHandle(m_procInfo.hThread);
	}

	*m_szFileName = L'\0';

	return TRUE;
}

//-------------------------------------------------------------------------------------
void CPort::SetConfig(LPPORTCONFIG pConfig)
{
	g_pLog->SetLogLevel(pConfig->nLogLevel);
	Initialize(pConfig);
	m_bLogonInvalidated = TRUE;
}

//-------------------------------------------------------------------------------------
LPCWSTR CPort::UserName() const
{
	return m_pJobInfo1
		? m_pJobInfo1->pUserName
		: (LPWSTR)L"";
}

//-------------------------------------------------------------------------------------
DWORD CPort::TotalPages() const
{
	m_pJobInfo1 ? m_pJobInfo1->TotalPages : 1;
	if (m_pJobInfo1->TotalPages == 0)
	{
		return 1;
	}
	else
	{
		return  m_pJobInfo1->TotalPages;
	}
}

//-------------------------------------------------------------------------------------
DWORD CPort::TotalCopies() const
{
	return m_pJobInfo2
		? m_pJobInfo2->pDevMode->dmCopies
		: 0;
}

//-------------------------------------------------------------------------------------
LPCWSTR CPort::ComputerName() const
{
	if (m_pJobInfo1)
	{
		//strip backslashes off
		LPWSTR pBuf = m_pJobInfo1->pMachineName;

		while (*pBuf == L'\\')
			pBuf++;

		return pBuf;
	}
	else
		return L"";
}

//-------------------------------------------------------------------------------------
LPWSTR CPort::JobTitle() const
{
	return m_pJobInfo1
		? m_pJobInfo1->pDocument
		: (LPWSTR)L"";
}

//-------------------------------------------------------------------------------------
LPWSTR CPort::Bin() const
{
	LPWSTR szBinName = nullptr;
	if (!m_pJobInfo2 || !m_pJobInfo2->pDevMode || (m_pJobInfo2->pDevMode->dmFields & DM_DEFAULTSOURCE) == 0)
	{
		szBinName = new WCHAR[1];
		szBinName[0] = L'\0';
		return szBinName;
	}

	switch (m_pJobInfo2->pDevMode->dmDefaultSource)
	{
	case DMBIN_AUTO:
		szBinName = new WCHAR[5];
		wcscpy_s(szBinName, 5, L"AUTO");
		break;
	case DMBIN_CASSETTE:
		szBinName = new WCHAR[9];
		wcscpy_s(szBinName, 9, L"CASSETTE");
		break;
	case DMBIN_ENVELOPE:
		szBinName = new WCHAR[9];
		wcscpy_s(szBinName, 9, L"ENVELOPE");
		break;
	case DMBIN_ENVMANUAL:
		szBinName = new WCHAR[11];
		wcscpy_s(szBinName, 11, L"ENVMANUAL");
		break;
	case DMBIN_FORMSOURCE:
		szBinName = new WCHAR[11];
		wcscpy_s(szBinName, 11, L"FORMSOURCE");
		break;
	case DMBIN_LARGECAPACITY:
		szBinName = new WCHAR[15];
		wcscpy_s(szBinName, 15, L"LARGECAPACITY");
		break;
	case DMBIN_LARGEFMT:
		szBinName = new WCHAR[11];
		wcscpy_s(szBinName, 11, L"LARGEFMT");
		break;
	case DMBIN_LOWER:
		szBinName = new WCHAR[7];
		wcscpy_s(szBinName, 7, L"LOWER");
		break;
	case DMBIN_MANUAL:
		szBinName = new WCHAR[8];
		wcscpy_s(szBinName, 8, L"MANUAL");
		break;
	case DMBIN_MIDDLE:
		szBinName = new WCHAR[8];
		wcscpy_s(szBinName, 8, L"MIDDLE");
		break;
	case DMBIN_TRACTOR:
		szBinName = new WCHAR[9];
		wcscpy_s(szBinName, 9, L"TRACTOR");
		break;
	case DMBIN_SMALLFMT:
		szBinName = new WCHAR[11];
		wcscpy_s(szBinName, 11, L"SMALLFMT");
		break;
	case DMBIN_UPPER:
		szBinName = new WCHAR[7];
		wcscpy_s(szBinName, 7, L"UPPER");
		break;
	default:
		if (m_pJobInfo2->pDevMode->dmDefaultSource >= DMBIN_USER)
		{
			WCHAR szUserBinName[16];
			swprintf_s(szUserBinName, LENGTHOF(szUserBinName), L"USER%hi", m_pJobInfo2->pDevMode->dmDefaultSource);
			size_t nLength = wcslen(szUserBinName);
			szBinName = new WCHAR[nLength + 1];
			wcscpy_s(szBinName, nLength + 1, szUserBinName);
		}
		else
		{
			WCHAR szBinNumber[4];
			swprintf_s(szBinNumber, LENGTHOF(szBinNumber), L"%hi", m_pJobInfo2->pDevMode->dmDefaultSource);
			size_t nLength = wcslen(szBinNumber);
			szBinName = new WCHAR[nLength + 1];
			wcscpy_s(szBinName, nLength + 1, szBinNumber);
		}
	}

	return szBinName;
}

//-------------------------------------------------------------------------------------
DWORD CPort::Logon()
{
	if (!m_bLogonInvalidated)
		return ERROR_SUCCESS;

	if (m_hToken)
	{
		CloseHandle(m_hToken);
		m_hToken = NULL;
	}

	if (!*m_szUser)
		return ERROR_SUCCESS;

	BOOL bUNC = wcschr(m_szUser, L'@') != NULL;

	if (!bUNC && !*m_szDomain)
	{
		g_pLog->Log(LOGLEVEL_WARNINGS, L"CPort::Logon: empty domain");
		return ERROR_BAD_ARGUMENTS;
	}

	if (!GetPrimaryToken(m_szUser, bUNC ? NULL : m_szDomain, m_szPassword, &m_hToken, &m_bRestrictedToken))
	{
		DWORD dwErr = GetLastError();
		g_pLog->Log(LOGLEVEL_WARNINGS, L"CPort::Logon: GetPrimaryToken failed - user = \"%s\", domain = \"%s\" (%i)",
			m_szUser,
			m_szDomain,
			dwErr);
		return dwErr;
	}

	m_bLogonInvalidated = FALSE;

	return ERROR_SUCCESS;
}

//-------------------------------------------------------------------------------------
DWORD CPort::RecursiveCreateFolder(LPCWSTR szPath)
{
	WCHAR szPathBuf[MAX_PATH + 1];
	WCHAR szParent[MAX_PATH + 1];
	LPCWSTR pPath = szPath;
	size_t len;

	/*strip off leading backslashes*/
	len = wcslen(szPath);
	if (len > 0 && ISSLASH(szPath[len - 1]))
	{
		/*make a copy of szPath only if needed*/
		wcscpy_s(szPathBuf, LENGTHOF(szPathBuf), szPath);
		pPath = szPathBuf;
		while (len > 0 && ISSLASH(szPathBuf[len - 1]))
		{
			szPathBuf[len - 1] = L'\0';
			len--;
		}
	}
	/*only drive letter left or the directory already exists*/
	if (len < 3 || DirectoryExists(pPath))
		return ERROR_SUCCESS;
	else
	{
		GetFileParent(pPath, szParent, LENGTHOF(szParent));
		if (wcscmp(pPath, szParent) == 0)
			return ERROR_SUCCESS;
		/*our parent must exist before we can get created*/
		DWORD dwRet = RecursiveCreateFolder(szParent);
		if (dwRet != ERROR_SUCCESS)
			return dwRet;
		if (!CreateDirectoryW(pPath, NULL))
			return GetLastError();
		return ERROR_SUCCESS;
	}
}

//-------------------------------------------------------------------------------------
DWORD CPort::CreateOutputPath()
{
	if (m_hToken)
	{
		if (!ImpersonateLoggedOnUser(m_hToken))
		{
			DWORD dwErr = GetLastError();
			g_pLog->Log(LOGLEVEL_ERRORS, L"CPort::CreateOutputPath: ImpersonateLoggedOnUser failed (%i)", dwErr);
			return dwErr;
		}
	}

	DWORD dwRet = RecursiveCreateFolder(m_szOutputPath);

	if (m_hToken)
		RevertToSelf();

	return dwRet;
}

/*
Copyright (C) 1997-2012, Ghostgum Software Pty Ltd.  All rights reserved.
This code (get_token_for_user) is part of RedMon (redmon.c).
*/
HANDLE CPort::get_token_for_user(LPCTSTR pUsername)
{
	DWORD dwProcs = 0;
	HANDLE hToken, hFullToken = NULL;
	std::vector<DWORD> dwProcesses(1024);

	/* no user */
	if (pUsername == NULL)
		return NULL;

	/* Go over the list for running processes, and find one which */
	/* has the same user */
	// the list of processes can be longer than the buffer: grow it until everything fits
	DWORD cbNeeded = 0;
	while (EnumProcesses(dwProcesses.data(), (DWORD)(dwProcesses.size() * sizeof(DWORD)), &cbNeeded) &&
		cbNeeded >= dwProcesses.size() * sizeof(DWORD) && dwProcesses.size() < (1u << 20))
		dwProcesses.resize(dwProcesses.size() * 2);
	dwProcs = cbNeeded / sizeof(DWORD);
	if (dwProcs > 0) {
		DWORD i;
		for (i = 0; (hFullToken == NULL) && (i < dwProcs); i++) {
			HANDLE hProc =
				OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ,
					FALSE, dwProcesses[i]);
			if (hProc != NULL) {
				if (OpenProcessToken(hProc, TOKEN_READ, &hToken)) {
					TOKEN_USER* pTU;
					DWORD dw;
					GetTokenInformation(hToken, TokenUser, NULL, 0, &dw);
					if (dw > 0) {
						HGLOBAL hglobal = GlobalAlloc(GPTR, dw);
						pTU = (TOKEN_USER*)GlobalLock(hglobal);
						if (GetTokenInformation(hToken, TokenUser, pTU,
							dw, &dw)) {
							TCHAR cName[255], cDomain[255];
							DWORD dwName = 255, dwDomain = 255;
							SID_NAME_USE use;
							if (LookupAccountSid(NULL, pTU->User.Sid, cName,
								&dwName, cDomain, &dwDomain, &use)) {
								if (_tcscmp(cName, pUsername) == 0) {
									HANDLE hTemp;
									/* Found a process of the same user */
									/* Create a token */
									if (OpenProcessToken(hProc,
										STANDARD_RIGHTS_REQUIRED |
										TOKEN_ASSIGN_PRIMARY |
										TOKEN_DUPLICATE |
										TOKEN_IMPERSONATE |
										TOKEN_QUERY |
										TOKEN_QUERY_SOURCE |
										TOKEN_ADJUST_PRIVILEGES |
										TOKEN_ADJUST_GROUPS |
										TOKEN_ADJUST_DEFAULT, &hTemp)) {
										SECURITY_ATTRIBUTES saAttr;
										/* Set the bInheritHandle flag so */
										/* pipe handles are inherited. */
										saAttr.nLength =
											sizeof(SECURITY_ATTRIBUTES);
										saAttr.bInheritHandle = TRUE;
										saAttr.lpSecurityDescriptor = NULL;
										if (!DuplicateTokenEx(hTemp,
											MAXIMUM_ALLOWED, NULL,
											SecurityImpersonation,
											TokenPrimary,
											&hFullToken))
											hFullToken = NULL;
										CloseHandle(hTemp);
									}
								}
							}
						}
						GlobalUnlock(hglobal);
						GlobalFree(hglobal);
					}
					CloseHandle(hToken);
					hToken = NULL;
				}
				CloseHandle(hProc);
			}
		}
	}

	/* When we got here, there's either a user token or NULL */
	return hFullToken;
}

void CPort::WriteToIniFile(LPCWSTR section, LPCWSTR key, LPCWSTR value, LPCTSTR path)
{
	WritePrivateProfileStringW(section, key, value, path);
}

wchar_t* CPort::convertCharArrayToLPCWSTR(const char* charArray)
{
	size_t charArrayLen = strlen(charArray);
	size_t bufferSize = MultiByteToWideChar(CP_ACP, 0, charArray, (int)charArrayLen, NULL, 0);
	wchar_t* wString = new wchar_t[bufferSize + 1];
	MultiByteToWideChar(CP_ACP, 0, charArray, (int)charArrayLen, wString, (int)bufferSize);
	wString[bufferSize] = L'\0';
	return wString;
}

#include <random>

void CPort::GenerateGuid()
{
	GUID guid;
	CoCreateGuid(&guid);

	wchar_t uuid_str[39];
	StringFromGUID2(*(const GUID*)&guid, uuid_str, sizeof(uuid_str) / sizeof(uuid_str[0]));

	wcscpy_s(m_uniqFileName, 260, uuid_str);
}

void CPort::SetFileName()
{
	wcsncpy_s(m_nszFileName, 260, m_uniqFileName, _TRUNCATE);
}

void CPort::SetInfPath()
{
	std::wstring path(m_szOutputPath);
	if (!path.empty() && path.back() != L'\\')
		path += L'\\';
	path += m_nszFileName;
	path += L".inf";

	wcsncpy_s(infpath, LENGTHOF(infpath), path.c_str(), _TRUNCATE);
}

void CPort::SetPsPath()
{
	std::wstring path(m_szOutputPath);
	if (!path.empty() && path.back() != L'\\')
		path += L'\\';
	path += m_nszFileName;
	path += L".ps";

	wcsncpy_s(pspath, LENGTHOF(pspath), path.c_str(), _TRUNCATE);
	wcsncpy_s(m_szFileName, LENGTHOF(m_szFileName), pspath, _TRUNCATE);
}

void CPort::WriteControlFile()
{
	WORD wBOM = 0xFEFF;
	DWORD NumberOfBytesWritten;
	HANDLE hFile = ::CreateFile(infpath, GENERIC_WRITE, 0, NULL, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, NULL);
	WriteFile(hFile, &wBOM, sizeof(WORD), &NumberOfBytesWritten, NULL);
	CloseHandle(hFile);

	WriteToIniFile(_T("0"), _T("SessionId"), _T("1"), infpath);
	WriteToIniFile(_T("0"), _T("WinStation"), _T("Console"), infpath);
	WriteToIniFile(_T("0"), _T("Username"), UserName(), infpath);
	WriteToIniFile(_T("0"), _T("ClientComputer"), ComputerName(), infpath);

	WCHAR ps[261];
	wcsncpy_s(ps, 261, m_nszFileName, _TRUNCATE);
	wcsncat_s(ps, 261, L".ps", _TRUNCATE);
	WriteToIniFile(_T("0"), _T("SpoolFileName"), ps, infpath);
	WriteToIniFile(_T("0"), _T("PrinterName"), m_szPrinterName, infpath);

	wchar_t bJobId[100];
	_itow_s(JobId(), bJobId, 10);
	WriteToIniFile(_T("0"), _T("JobId"), bJobId, infpath);
	WriteToIniFile(_T("0"), _T("DocumentTitle"), JobTitle(), infpath);

	wchar_t bTotalPages[10];
	_itow_s(TotalPages(), bTotalPages, 10);
	WriteToIniFile(_T("0"), _T("TotalPages"), bTotalPages, infpath);

	wchar_t bTotalCopies[10];
	_itow_s(TotalCopies(), bTotalCopies, 10);
	WriteToIniFile(_T("0"), _T("Copies"), bTotalCopies, infpath);

	WriteToIniFile(_T("0"), _T("Typ"), _T("ps"), infpath);
	WriteToIniFile(_T("0"), _T("JobCounter"), _T("0"), infpath);
}

static std::wstring GetEnvVarString(LPCWSTR name)
{
	DWORD len = GetEnvironmentVariableW(name, NULL, 0);
	if (len == 0)
		return std::wstring();
	std::wstring val(len, L'\0');
	DWORD copied = GetEnvironmentVariableW(name, &val[0], len);
	if (copied == 0)
		return std::wstring();
	val.resize(copied);
	return val;
}

// Creates a folder that only SYSTEM and the administrators can use, or checks that an existing one is a plain folder
// (not a junction or a link). Nobody else can then redirect or change what SYSTEM writes in it.
static bool CreateFolderWithSddl(const std::wstring& path, LPCWSTR sddl)
{
	DWORD attrs = GetFileAttributesW(path.c_str());
	if (attrs == INVALID_FILE_ATTRIBUTES)
	{
		PSECURITY_DESCRIPTOR psd = NULL;
		if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, SDDL_REVISION_1, &psd, NULL))
			return false;

		SECURITY_ATTRIBUTES sa;
		sa.nLength = sizeof(sa);
		sa.lpSecurityDescriptor = psd;
		sa.bInheritHandle = FALSE;
		BOOL ok = CreateDirectoryW(path.c_str(), &sa);
		DWORD err = GetLastError();
		LocalFree(psd);
		if (!ok && err != ERROR_ALREADY_EXISTS)
			return false;
		attrs = GetFileAttributesW(path.c_str());
	}

	return attrs != INVALID_FILE_ATTRIBUTES &&
		(attrs & FILE_ATTRIBUTE_DIRECTORY) != 0 &&
		(attrs & FILE_ATTRIBUTE_REPARSE_POINT) == 0;
}

// The spool folder of the jobs that come from the network: ProgramData, ButeoPDF, Spool, user_<name>. Users cannot
// write in it (the installer creates the first two levels with the same permissions). Empty if it cannot be created
// safely: the job is then refused instead of using a folder somebody else controls.
static std::wstring BuildFallbackSpoolDir(LPCWSTR userName)
{
	PWSTR pszProgramData = NULL;
	if (FAILED(SHGetKnownFolderPath(FOLDERID_ProgramData, 0, NULL, &pszProgramData)) || !pszProgramData)
		return std::wstring();
	std::wstring root = pszProgramData;
	CoTaskMemFree(pszProgramData);

	root += L"\\ButeoPDF";
	std::wstring spool = root + L"\\Spool";

	std::wstring name = L"user_";
	for (const wchar_t* p = userName; p && *p && name.size() < 64; ++p)
		name += (iswalnum(*p) || *p == L'.' || *p == L'-' || *p == L'_') ? *p : L'_';
	std::wstring dir = spool + L"\\" + name;

	if (!CreateFolderWithSddl(root, L"D:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)") ||
		!CreateFolderWithSddl(spool, L"D:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)") ||
		!CreateFolderWithSddl(dir, L"D:PAI(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)"))
		return std::wstring();

	return dir + L"\\";
}

bool CPort::IsLocalJob() const
{
	wchar_t hostname[MAX_COMPUTERNAME_LENGTH + 1];
	DWORD hostnameLength = MAX_COMPUTERNAME_LENGTH + 1;
	if (!GetComputerNameW(hostname, &hostnameLength))
		return false;

	wchar_t jobhostname[256];
	wcsncpy_s(jobhostname, LENGTHOF(jobhostname), ComputerName(), _TRUNCATE);
	return _wcsicmp(jobhostname, hostname) == 0;
}

void CPort::SetHomeDirectory(HANDLE hToken)
{
	wchar_t hostname[256];
	DWORD hostnameLength = sizeof(hostname) / sizeof(wchar_t);
	GetComputerNameW(hostname, &hostnameLength);

	for (wchar_t* p = hostname; *p; ++p)
	{
		*p = towlower(*p);
	}

	wchar_t jobhostname[256];
	wcscpy_s(jobhostname, MAX_COMPUTERNAME_LENGTH + 1, ComputerName());
	for (wchar_t* p = jobhostname; *p; ++p)
	{
		*p = towlower(*p);
	}

	int result = wcscmp(jobhostname, hostname);

	std::wstring tempDir;
	if (result == 0)
	{
		PWSTR pszLocalAppData = NULL;
		HRESULT hr = SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, hToken, &pszLocalAppData);
		if (SUCCEEDED(hr) && pszLocalAppData)
		{
			g_pLog->Log(LOGLEVEL_ALL, L" Local Print Job");
			tempDir = pszLocalAppData;
			CoTaskMemFree(pszLocalAppData);
			if (!tempDir.empty() && tempDir.back() != L'\\')
				tempDir += L'\\';
			tempDir += L"Temp\\ButeoPDF\\Spool";
		}
		else
		{
			if (pszLocalAppData)
				CoTaskMemFree(pszLocalAppData);
			g_pLog->Log(LOGLEVEL_ERRORS, L" The profile folder of the user is not available, the job is refused");
			tempDir.clear();
		}
	}
	else
	{
		g_pLog->Log(LOGLEVEL_ALL, L" Network Print Job");
		tempDir = BuildFallbackSpoolDir(UserName());
		if (tempDir.empty())
			g_pLog->Log(LOGLEVEL_ERRORS, L" The protected spool folder cannot be created, the job is refused");
	}

	wcsncpy_s(m_szOutputPath, LENGTHOF(m_szOutputPath), tempDir.c_str(), _TRUNCATE);
	wcsncpy_s(m_nszOutputPath, LENGTHOF(m_nszOutputPath), tempDir.c_str(), _TRUNCATE);
	g_pLog->Log(LOGLEVEL_ALL, L" TempDirectory:         %s", tempDir.c_str());
}