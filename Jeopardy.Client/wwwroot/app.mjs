import { open } from "/browser/Jeopardy.Client.mjs";

const joinAddress = fetch("/join-address").then(response => response.text());
const app = await open();
app.start(location.origin, await joinAddress);
document.documentElement.dataset.ready = "true";
