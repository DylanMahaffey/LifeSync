import { useState } from "react";
import { useLocation, useNavigate } from "react-router";

/** A form whose answers are kept in the page's address, so that they are still there after a reload or going back. */
export function useAddressForm<T>(read: (address: URLSearchParams) => T) {
  const { search: address } = useLocation();
  const [shownAddress, setShownAddress] = useState(address);
  const [draft, setDraft] = useState(() => read(new URLSearchParams(address)));
  const navigate = useNavigate();

  // Going back changes the address, so the form has to follow it.
  if (shownAddress !== address) {
    setShownAddress(address);
    setDraft(read(new URLSearchParams(address)));
  }

  const show = (next: string) => {
    void navigate({ search: next }, { replace: next === address }); // The same answers twice don't need two steps back.
  };

  return { draft, setDraft, show };
}
