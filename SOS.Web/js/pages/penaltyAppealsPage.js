const target = new URL("./restore-requests.html", location.href);
target.search = location.search;
location.replace(target);
