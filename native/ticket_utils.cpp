#include "ticket_utils.h"

int
p4_get_ticket_impl(const char* port, const char* user, const char* ticketFilePath,
                   char** ticketOut, char** errOut)
{
    if (!ticketOut || !errOut)
    {
        return -1;
    }

    *ticketOut = nullptr;
    *errOut = nullptr;

    if (!port || !*port || !user || !*user)
    {
        set_err(errOut, "port and user are required");
        return -1;
    }

    StrBuf ticketPath;
    if (ticketFilePath && *ticketFilePath)
    {
        ticketPath.Set(ticketFilePath);
    }
    else
    {
        HostEnv env;
        if (!env.GetTicketFile(ticketPath))
        {
            set_err(errOut, "unable to resolve ticket file via HostEnv::GetTicketFile");
            return -1;
        }
    }

    Ticket ticketReader(&ticketPath);
    StrRef portRef(port);
    StrRef userRef(user);
    char* ticket = ticketReader.GetTicket(portRef, userRef);
    if (!ticket || !*ticket)
    {
        std::string lookupMessage = "no matching ticket found for port='";
        lookupMessage += port;
        lookupMessage += "' user='";
        lookupMessage += user;
        lookupMessage += "' ticketFile='";
        lookupMessage += ticketPath.Text() ? ticketPath.Text() : "<unknown>";
        lookupMessage += "'";
        set_err(errOut, lookupMessage);
        return -1;
    }

    const size_t len = std::strlen(ticket);
    *ticketOut = static_cast<char*>(std::malloc(len + 1));
    if (!*ticketOut)
    {
        set_err(errOut, "failed to allocate ticket buffer");
        return -1;
    }

    std::memcpy(*ticketOut, ticket, len + 1);
    return 0;
}
