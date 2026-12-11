-- Öffnet das Dashboard und startet vorher bei Bedarf den Dienst.
property dashboardUrl : "http://127.0.0.1:5080"
property serviceLabel : "de.dennis.garmindashboard"

on isRunning()
	try
		return (do shell script "/usr/bin/curl -fsS --max-time 2 " & dashboardUrl & "/health") is "GarminDashboard ok"
	on error
		return false
	end try
end isRunning

on startService()
	set plistPath to (POSIX path of (path to home folder)) & "Library/LaunchAgents/" & serviceLabel & ".plist"
	-- Nicht geladen: laden. Geladen, aber beendet: starten.
	do shell script "domain=gui/$(/usr/bin/id -u); /bin/launchctl bootstrap $domain " & quoted form of plistPath & " 2>/dev/null || /bin/launchctl kickstart $domain/" & serviceLabel
end startService

on run
	if not isRunning() then
		try
			startService()
		on error
			display alert "Garmin Dashboard ist nicht installiert" message "Führe im Projektordner scripts/install.sh aus." as critical
			return
		end try
		repeat 60 times
			if isRunning() then exit repeat
			delay 0.5
		end repeat
	end if

	if isRunning() then
		open location dashboardUrl
	else
		set logFile to (POSIX path of (path to home folder)) & "Library/Logs/GarminDashboard/app.log"
		set answer to display alert "Garmin Dashboard startet nicht" message "Der Dienst antwortet nicht. Das Protokoll kann helfen." as critical buttons {"Protokoll öffnen", "OK"} default button "OK"
		if button returned of answer is "Protokoll öffnen" then do shell script "/usr/bin/open -t " & quoted form of logFile
	end if
end run
