## Adding a P4 API Call

The user will provide you with a p4 CLI call to create an API endpoint for, along with a sample of the JSON output the CLI returns in order to create the approprate response object.  Below are high level instructions on what you need to do to create the new API call:

* Read the methods in `PerforceServiceExtensions.cs` to understand the pattern. This file holds the majority of our P4 calls, where `src/B4U.Perforce/PerforceService.cs` contains the base `RunXYZ` calls we need.
* Create a record for the response in `src/B4U.Perforce/Records`.
* Place the new method in `PerforceServiceExtensions.cs`.
* Sometimes an api call only return one object, like `p4 info`, in which case the method would return a single record, otherwise the method would return IReadOnlyList<T> where T is the record type.
* If the p4 command takes in multiple arguments, the API method should do the same.